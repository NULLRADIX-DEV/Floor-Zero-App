import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { standardLook } from '../figure/look';
import { nearestOpen } from '../floor/grid';
import { pieces } from '../floor/pieces';
import { seats } from '../floor/seats';
import type { Seat, Spot } from '../floor/shapes';
import type { Gesture } from '../office';
import { ceoId, type OfficePerson, type OfficeState } from '../state';
import { Body, type Turns } from './body';
import { Steering, type Steer } from './ceo';
import { goalOf, type Goal } from './goal';
import { besides } from './passing';
import { deskSpot, Places } from './places';
import type { Chair, Company, Counts } from './shapes';
import { chairAt } from './sitting';
import { Steady } from './steady';

export type { Steer } from './ceo';

const thinkEvery = pace.steadyPose / 3; // seconds, goals need no more
const greetingReach = 2.6;
const freeAwake = 0.62;
const waysPerFrame = 1; // looking for a way costs, the others go on a frame or two
const ownChair = 1; // metres from his seat within which the CEO is sent to sit

const ceoSeat = seats.find((seat) => seat.id === ceoId)!;
const deskIds = new Set(pieces.flatMap((piece) => (piece.kind === 'desk' ? [piece.id] : [])));

const ceoSpot = deskSpot(ceoSeat, 'read');

interface Member {
  person: OfficePerson;
  body: Body;
  steady: Steady | null;
  goal: Goal;
  awake: Spring;
}

interface SeatChair {
  readonly seat: Seat;
  readonly rest: Readonly<Chair>;
  readonly chair: { id: string; x: number; z: number; yaw: number };
}

const seatChairs: readonly Omit<SeatChair, 'chair'>[] = seats
  .filter((seat) => seat.chair)
  .map((seat) => {
    const piece = pieces.find((one) => one.kind === 'chair' && one.id === seat.id)!;
    return { seat, rest: { id: seat.id, x: piece.x, z: piece.z, yaw: piece.yaw } };
  });

const keyOf = (goal: Goal) => `${goal.where}:${goal.pose}:${goal.partner}`;
const awakeOf = (person: OfficePerson) => (person.activity === 'free' ? freeAwake : 1);

export class Sim implements Company {
  readonly figures: Body[];
  readonly active = new Set<string>([ceoId]);
  time = 0;
  private readonly chairsBySeat: ReadonlyMap<string, SeatChair> = new Map(
    seatChairs.map(({ seat, rest }) => [seat.id, { seat, rest, chair: { ...rest } }]),
  );
  readonly chairs: readonly Chair[] = [...this.chairsBySeat.values()].map(({ chair }) => chair);
  private readonly ceo = new Body(ceoId, standardLook(ceoId, ceoId));
  private readonly steering = new Steering();
  private readonly turns: Turns = { left: waysPerFrame };
  private readonly members = new Map<string, Member>();
  private readonly places = new Places();
  private people: readonly OfficePerson[] = [];
  private now: number;
  private motion: boolean;
  private sinceThought = 0;
  private dirty = true; // goals have to be read again
  private news = false; // something to draw that no goal tells
  private changed = true;
  private placed = '';
  private arrived = false; // whether there was a first state

  constructor(start: { now: number; motion: boolean }) {
    this.now = start.now;
    this.motion = start.motion;
    this.ceo.awake = 1;
    this.ceo.aim(ceoSpot, 'read');
    this.ceo.settle(0);
    this.figures = [this.ceo];
  }

  figure(id: string): Body | null {
    return this.figures.find((body) => body.id === id) ?? null;
  }

  deskOf(person: string): string | null {
    return person === ceoId ? ceoSeat.id : this.places.deskOf(person);
  }

  set(state: OfficeState): void {
    this.people = state.people;
    this.ceo.look = state.ceo;
    this.dirty = true;
    this.news = true;
    const present = new Set(state.people.map((person) => person.id));
    for (const id of this.members.keys()) if (!present.has(id)) this.members.delete(id);
    for (const person of state.people) {
      const member = this.members.get(person.id);
      if (member) {
        member.person = person;
        member.body.look = person.look;
        member.body.hand = person.hand;
      } else this.join(person);
    }
    if (!this.arrived) this.settle(this.now);
    else if ([...this.members.values()].some((member) => !member.steady)) this.think(false);
    this.arrived = true;
    this.list();
    this.furnish();
  }

  feel(person: string, good: boolean): void {
    const body = this.figure(person);
    if (!body || !this.motion) return;
    const standing = body.seated < 0.5;
    if (good) body.feel(standing ? 'cheer' : 'cheerSeated', pace.cheer);
    else body.feel(standing ? 'slumpStanding' : 'slump', pace.slump);
  }

  say(person: string, text: string): void {
    this.figure(person)?.say(text);
    this.news = true;
  }

  steer(input: Steer | null): void {
    this.steering.take(input);
    if (!this.steering.held) return;
    this.ceo.release(this.steering);
    this.ceo.calm();
    this.dirty = true;
  }

  walkTo(x: number, z: number): void {
    const sits = Math.hypot(x - ceoSeat.x, z - ceoSeat.z) < ownChair;
    const open = nearestOpen(x, z);
    if (!open) return;
    const goal = besides(
      open,
      this.figures.filter((body) => body !== this.ceo && !body.walking),
    );
    this.ceo.release(this.steering);
    this.steering.stop();
    const spot: Spot = {
      id: `walk:${goal.x}:${goal.z}`,
      ...goal,
      yaw: Number.NaN, // stays turned as he arrives
      pose: 'stand',
      seat: null,
      label: '',
      pair: null,
    };
    if (sits) this.ceo.aim(ceoSpot, 'read', pace.stroll);
    else this.ceo.aim(spot, 'stand', pace.stroll);
    this.dirty = true;
  }

  act(gesture: Gesture): void {
    if (!this.motion) return;
    this.ceo.feel(gesture, pace[gesture]);
  }

  // who the CEO could talk to
  nearby(): string | null {
    return this.closest()?.id ?? null;
  }

  greet(): string | null {
    const nearest = this.closest();
    if (!nearest) return null;
    nearest.greet(this.ceo);
    this.ceo.greet(nearest);
    this.dirty = true;
    return nearest.id;
  }

  step(seconds: number, now: number): void {
    if (seconds > pace.longestStep) {
      this.settle(now);
      return;
    }
    this.now = now;
    if (seconds <= 0) return;
    const fresh = this.dirty || this.news;
    this.news = false;
    this.sinceThought += seconds;
    const due = this.dirty || this.sinceThought >= thinkEvery;

    if (this.motion) {
      this.time += seconds;
      if (due) this.think(false);
      this.turns.left = waysPerFrame;
      for (const body of this.figures) {
        const steering = body === this.ceo ? this.steering : null;
        body.step(this.time, seconds, this.figures, steering, this.turns);
      }
      for (const member of this.members.values()) {
        // the light rises once they are there to be seen
        if (!member.body.placed) continue;
        pull(member.awake, awakeOf(member.person), pace.dimRate, seconds);
        member.body.awake = member.awake.value;
      }
      this.changed = true;
    } else {
      // pose time stands still, only new goals and the hand of the CEO show
      const steered = this.steering.moving;
      let gone = false;
      for (const body of this.figures) gone = body.pass(seconds) || gone;
      if (steered) this.ceo.step(this.time, seconds, this.figures, this.steering);
      const moved = due && this.think(true);
      if (fresh || moved) this.settleBodies();
      else if (steered) this.ceo.settle(this.time);
      this.changed = fresh || moved || steered || gone;
    }
    this.furnish();
  }

  settle(now: number): void {
    this.now = now;
    this.steering.stop();
    this.think(true);
    this.settleBodies();
    this.changed = true;
    this.furnish();
  }

  setMotion(on: boolean): void {
    this.motion = on;
    this.dirty = true;
  }

  counts(): Counts {
    const counts = { working: 0, waiting: 0, archive: 0, pause: 0 };
    for (const { goal, person, body } of this.members.values()) {
      if (!body.placed) continue;
      if (goal.where === 'pause') counts.pause += 1;
      else if (goal.where === 'archive') counts.archive += 1;
      else if (person.hand || person.activity === 'waiting') counts.waiting += 1;
      else counts.working += 1;
    }
    return counts;
  }

  still(): boolean {
    return !this.motion && !this.dirty && !this.news && !this.changed;
  }

  private closest(): Body | null {
    let nearest: Body | null = null;
    let closest = greetingReach;
    for (const body of this.figures) {
      const away = Math.hypot(body.x - this.ceo.x, body.z - this.ceo.z);
      if (body === this.ceo || away >= closest) continue;
      nearest = body;
      closest = away;
    }
    return nearest;
  }

  private join(person: OfficePerson): void {
    const body = new Body(person.id, person.look);
    body.hand = person.hand;
    const goal = goalOf(person, this.now);
    this.members.set(person.id, {
      person,
      body,
      goal,
      steady: null,
      awake: { value: 0, speed: 0 },
    });
  }

  // the CEO and everybody who has a place, in the order of the state
  private list(): void {
    this.figures.length = 1;
    for (const person of this.people) {
      const body = this.members.get(person.id)!.body;
      if (body.placed) this.figures.push(body);
    }
  }

  // goals and places, true when somebody has to be somewhere else
  private think(atOnce: boolean): boolean {
    const elapsed = this.sinceThought;
    this.sinceThought = 0;
    let key = '';
    const goals = new Map<string, Goal>();
    for (const member of this.members.values()) {
      const goal = goalOf(member.person, this.now);
      if (atOnce || !member.steady) {
        member.steady = new Steady(goal);
        member.goal = goal;
      } else member.goal = member.steady.take(goal, elapsed);
      goals.set(member.person.id, member.goal);
      key += `${member.person.id}:${keyOf(member.goal)};`;
    }
    // pause spots change with the time
    if (key.includes(':pause:')) key += Math.floor(this.now / 1000);
    if (!this.dirty && !atOnce && key === this.placed) return false;
    const moved = key !== this.placed;
    this.placed = key;
    this.dirty = false;

    const spots = this.places.take(goals, this.people, this.now);
    const appearing: Body[] = [];
    for (const member of this.members.values()) {
      const spot = spots.get(member.person.id);
      if (spot) {
        if (!member.body.placed) appearing.push(member.body);
        member.body.aim(spot, member.goal.pose ?? spot.pose);
      }
      const partner = member.goal.where === 'stay' ? member.goal.partner : null;
      member.body.partner = this.bodyOf(partner);
      // with motion off nobody sees a light rise
      if (member.body.placed && (atOnce || !this.motion)) {
        member.awake.value = awakeOf(member.person);
        settle(member.awake, member.awake.value);
        member.body.awake = member.awake.value;
      }
    }
    this.appear(appearing);
    return moved;
  }

  private bodyOf(id: string | null): Body | null {
    if (id === ceoId) return this.ceo;
    return id === null ? null : (this.members.get(id)?.body ?? null);
  }

  // whoever gets a first place stands there at once, only the light has to rise
  private appear(bodies: readonly Body[]): void {
    if (bodies.length === 0) return;
    this.list();
    for (const body of bodies) body.settle(this.time);
  }

  private settleBodies(): void {
    this.list();
    for (const body of this.figures) body.settle(this.time, !this.motion);
  }

  private furnish(): void {
    for (const { rest, chair } of this.chairsBySeat.values()) {
      chair.x = rest.x;
      chair.z = rest.z;
      chair.yaw = rest.yaw;
    }
    for (const body of this.figures) {
      const seat = body.usedSeat;
      if (!seat) continue;
      const found = this.chairsBySeat.get(seat.id);
      if (found) chairAt(found.chair, seat, found.rest, body.seated);
    }
    this.active.clear();
    this.active.add(ceoId);
    for (const body of this.figures) {
      const seat = body.usedSeat;
      if (!seat || body.seated < 1 || !deskIds.has(seat.id)) continue;
      const member = this.members.get(body.id);
      if (member && member.person.activity !== 'free') this.active.add(seat.id);
    }
  }
}
