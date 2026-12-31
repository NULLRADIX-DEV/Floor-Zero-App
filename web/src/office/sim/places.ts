import type { PoseId } from '../figure/poseId';
import { roomOfTeam } from '../floor/rooms';
import { seatOf, seats } from '../floor/seats';
import type { Seat, Spot } from '../floor/shapes';
import { archiveSpots, behind, planningSpots } from '../floor/spots';
import type { OfficePerson } from '../state';
import type { Goal } from './goal';
import { pausesAt } from './pauses';

const compare = (a: string, b: string) => (a < b ? -1 : a > b ? 1 : 0);

// whoever stands there first, then first come, first served
const inOrder = (people: readonly OfficePerson[], there: (person: OfficePerson) => boolean) =>
  [...people].sort(
    (a, b) => Number(there(b)) - Number(there(a)) || a.since - b.since || compare(a.id, b.id),
  );

// every one of them waits for a partner among them, so one of that circle has to sit down
function firstToSit(
  waiting: readonly OfficePerson[],
  there: (person: OfficePerson) => boolean,
  partnerOf: (person: OfficePerson) => string,
): OfficePerson {
  const path: OfficePerson[] = [];
  let one = waiting[0]!;
  while (!path.includes(one)) {
    path.push(one);
    one = waiting.find((other) => other.id === partnerOf(one))!;
  }
  const circle = path.slice(path.indexOf(one));
  return circle.sort((a, b) => Number(there(a)) - Number(there(b)) || compare(a.id, b.id))[0]!;
}

function keepDesks(desks: Map<string, Seat>, people: readonly OfficePerson[]) {
  const present = new Set(people.map((person) => person.id));
  for (const id of desks.keys()) if (!present.has(id)) desks.delete(id);

  const taken = new Set([...desks.values()].map((seat) => seat.id));
  const hasOwn = (person: OfficePerson) => seats.some((seat) => seat.id === person.role);
  const newcomers = people
    .filter((person) => !desks.has(person.id))
    .sort((a, b) => Number(hasOwn(b)) - Number(hasOwn(a)) || compare(a.id, b.id));
  for (const person of newcomers) {
    const seat = seatOf(person.role, roomOfTeam(person.team), taken);
    if (!seat) continue;
    desks.set(person.id, seat);
    taken.add(seat.id);
  }
}

export const deskSpot = (seat: Seat, pose: PoseId): Spot => ({
  id: seat.id,
  x: seat.x,
  z: seat.z,
  yaw: seat.yaw,
  pose,
  seat,
  label: 'Am Schreibtisch',
  pair: null,
});

export class Places {
  private readonly desks = new Map<string, Seat>();
  private spots: ReadonlyMap<string, Spot> = new Map();

  deskOf(person: string): string | null {
    return this.desks.get(person)?.id ?? null;
  }

  // now: epoch milliseconds
  take(
    goals: ReadonlyMap<string, Goal>,
    people: readonly OfficePerson[],
    now: number,
  ): ReadonlyMap<string, Spot> {
    keepDesks(this.desks, people);

    const places = new Map<string, Spot>();
    const used = new Set<string>();
    const give = (id: string, spot: Spot) => {
      places.set(id, spot);
      used.add(spot.id);
    };
    const sit = (id: string, pose: PoseId) => {
      const seat = this.desks.get(id);
      if (seat) give(id, deskSpot(seat, pose));
    };
    const wanting = (where: Goal['where']) =>
      people.filter((person) => goals.get(person.id)?.where === where);
    const present = (id: string, spots: readonly Spot[]) =>
      spots.find((spot) => spot.id === this.spots.get(id)?.id);

    const queue = (persons: readonly OfficePerson[], spots: readonly Spot[]) => {
      for (const person of inOrder(persons, (one) => !!present(one.id, spots))) {
        const spot = [present(person.id, spots), ...spots].find((one) => one && !used.has(one.id));
        if (spot) give(person.id, spot);
        else sit(person.id, 'read');
      }
    };

    for (const { id } of wanting('stay')) {
      const spot = this.spots.get(id);
      if (spot) give(id, spot);
      else sit(id, 'rest');
    }
    for (const { id } of wanting('desk')) sit(id, 'rest');

    queue(wanting('archive'), archiveSpots);

    const [board, ...chairs] = planningSpots as [Spot, ...Spot[]];
    const planners = wanting('planning');
    const drawer =
      planners.find((person) => person.role === 'cto') ??
      planners.find((person) => present(person.id, [board])) ??
      [...planners].sort((a, b) => compare(a.id, b.id))[0];
    if (drawer && !used.has(board.id)) give(drawer.id, board);
    queue(
      planners.filter((person) => !places.has(person.id)),
      chairs,
    );

    const free = wanting('pause').map((person) => person.id);
    const pauses = pausesAt(free, now, used);
    for (const id of free) {
      const spot = pauses.get(id);
      if (spot) give(id, spot);
      else sit(id, 'rest');
    }

    // a reviewer comes after the partner, only then it shows whether the partner sits
    const partnerOf = (person: OfficePerson) => goals.get(person.id)!.partner!; // held by Steady
    const stands = (person: OfficePerson) => {
      const desk = this.desks.get(partnerOf(person));
      return !!desk && !!present(person.id, [behind(desk)]);
    };
    let waiting = inOrder(wanting('behind'), stands);
    while (waiting.length > 0) {
      const next =
        waiting.find((person) => !waiting.some((other) => other.id === partnerOf(person))) ??
        firstToSit(waiting, stands, partnerOf);
      waiting = waiting.filter((person) => person !== next);
      const desk = this.desks.get(partnerOf(next));
      const over = desk && places.get(partnerOf(next))?.seat?.id === desk.id ? behind(desk) : null;
      if (over && !used.has(over.id)) give(next.id, over);
      else sit(next.id, 'read');
    }

    this.spots = places;
    return places;
  }
}
