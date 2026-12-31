import { PerspectiveCamera } from 'three';
import { floorSize, roomAt, rooms } from '../floor/rooms';
import type { Point } from '../floor/shapes';
import type { Edges, Place, ViewId } from '../office';
import type { Company, Figure } from '../sim/shapes';
import { ceoId } from '../state';
import type { Lens } from '../views/view';
import { Axis } from './axis';
import { clearAzimuth, duck, headHeight, hidden } from './sight';
import { aim, hit, project, type ScreenPoint } from './projection';
import { furthest, keepsAzimuth, nearest, shotOf, spreads, type At, type Free } from './shots';

// what a finger holds: a point of the floor, and how far below the finger it was taken
export interface Grip {
  point: Point;
  drop: number;
}

type Figures = Pick<Company, 'figure'>;
interface Stand {
  x: number;
  z: number;
  yaw: number;
  seated: number;
}

const flattest = 0.12;
const steepest = 1.42;
const wide = spreads.solid;
const turn = 2 * Math.PI;
// how many pixels of the middle one pixel of a gripped floor may be worth
const gripWorth = 3;
// a face turned further than this from the lens is not seen
const facesLens = 1.3;
// metres and turn per frame below which somebody stands still
const still = 0.002;
// metres from where the angle was chosen that ask for another look
const gone = 0.15;

const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value));
const follows = (place: Place) => place.level === 'person' || place.level === 'walk';
const nearestTurn = (angle: number, to: number) => angle - turn * Math.round((angle - to) / turn);

export class OfficeCamera {
  readonly three = new PerspectiveCamera();
  readonly lens: Lens = { x: 0, y: 0, z: 0, distance: 1, azimuth: 0, polar: 1, spread: wide };

  private readonly probe = new PerspectiveCamera();
  // size: logarithm of half the height the picture shows at its middle
  private readonly x = new Axis();
  private readonly y = new Axis();
  private readonly z = new Axis();
  private readonly size = new Axis();
  private readonly azimuth = new Axis();
  private readonly polar = new Axis();
  // flatter than the place wants, to see under a lamp
  private readonly dip = new Axis();
  private readonly shiftX = new Axis();
  private readonly shiftY = new Axis();

  private screen = { width: 0, height: 0 };
  private edges: Edges = { top: 0, right: 0, bottom: 0, left: 0 };
  private current: Place = { level: 'overview' };
  private id: ViewId = 'solid';
  private share = 1;
  private moving = true;
  private figures: Figures | null = null;
  private owned = true; // the goal comes from the place, not from the user
  private facing: number | null = null;
  private chosen: Stand | null = null; // where the one looked at was when the angle was chosen
  private last: Stand | null = null;
  private turned = false; // the user has set the angle
  private kept: number | null = null; // the azimuth a change of view starts from
  private gripped: { grip: Grip; at: ScreenPoint } | null = null;
  private pivot: Point | null = null;
  private unseen = true;
  private picture = '';
  moved = false; // whether the last step changed the picture
  steered: () => void = () => {}; // the hand took the camera from its place

  get place(): Place {
    return this.current;
  }

  get shown(): ViewId {
    return this.id;
  }

  // the distance the camera is on its way to, as the solid lens measures it
  get distance(): number {
    return Math.exp(this.size.taken ? this.size.held : this.size.goal) / wide;
  }

  reach(place: Place): number {
    const shot = shotOf(this.id, place, this.freeSpace(), this.at(place));
    return (shot.distance * shot.spread) / wide;
  }

  go(place: Place): void {
    this.current = place;
    this.kept = null;
    this.reclaim();
  }

  view(id: ViewId, share: number): void {
    this.share = share;
    if (id === this.id) return;
    this.id = id;
    this.kept = this.current.level === 'person' && !this.unseen ? this.azimuth.value : null;
    this.reclaim();
  }

  motion(on: boolean): void {
    this.moving = on;
  }

  cover(edges: Edges): void {
    this.edges = { ...edges };
    this.aimGoals();
  }

  free(size: { width: number; height: number }): void {
    this.screen = { width: size.width, height: size.height };
    this.aimGoals();
  }

  step(seconds: number, sim: Figures): void {
    this.figures = sim;
    if (!this.screen.width) return;
    this.aimGoals();
    const jump = !this.moving || this.unseen;
    this.unseen = false;
    this.advance((axis) => (jump ? axis.settle() : axis.step(seconds)), seconds);
  }

  settle(): void {
    if (!this.screen.width) return;
    this.aimGoals();
    this.unseen = false;
    this.advance((axis) => axis.settle(), 0);
  }

  // where the middle of the place lies on the screen
  get middle(): ScreenPoint {
    const { width, height } = this.screen;
    return { x: width / 2 - this.shiftX.value, y: height / 2 - this.shiftY.value };
  }

  project(point: { x: number; y: number; z: number }): { x: number; y: number; depth: number } {
    return project(this.three, this.screen, point);
  }

  floorAt(x: number, y: number, height = 0): Point | null {
    return hit(this.three, this.screen, { x, y }, height);
  }

  // a finger too close to the horizon takes hold as if it were in the middle
  grip(at: ScreenPoint): Grip | null {
    const drop = at.y < this.highestRow() ? this.middle.y - at.y : 0;
    const point = this.floorAt(at.x, at.y + drop);
    return point && { point, drop };
  }

  // keeps the gripped point of the floor under the finger
  carry(grip: Grip, at: ScreenPoint): void {
    if (follows(this.current) || !this.take()) return;
    this.repivot(null);
    this.gripped = { grip, at };
  }

  turn(azimuth: number, polar: number): void {
    if (!(azimuth || polar) || !this.take()) return;
    this.keepAngle();
    if (azimuth) this.azimuth.hold(this.azimuth.held + azimuth);
    if (polar) this.polar.hold(clamp(this.polar.held + polar, flattest, steepest));
  }

  stretch(factor: number): void {
    if (!this.take()) return;
    this.repivot(null);
    this.size.hold(this.within(this.size.held + Math.log(factor)));
  }

  zoom(factor: number, at: ScreenPoint | null): void {
    if (!this.screen.width) return;
    const size = this.size.goal;
    const hit = at && !follows(this.current) ? this.floorAt(at.x, at.y) : null;
    this.repivot(
      hit && { x: clamp(hit.x, 0, floorSize.width), z: clamp(hit.z, 0, floorSize.depth) },
    );
    this.take();
    this.size.goal = this.within(size + Math.log(factor));
  }

  swing(azimuth: number, polar: number): void {
    if (!this.take()) return;
    this.keepAngle();
    this.azimuth.goal += azimuth;
    this.polar.goal = clamp(this.polar.goal + polar, flattest, steepest);
  }

  slide(x: number, z: number): void {
    if (follows(this.current) || !this.take()) return;
    this.x.goal = clamp(this.x.goal + x, 0, floorSize.width);
    this.z.goal = clamp(this.z.goal + z, 0, floorSize.depth);
  }

  release(): void {
    this.gripped = null;
    const { width, depth } = floorSize;
    const limits: [Axis, number, number][] = [
      [this.x, 0, width],
      [this.y, -Infinity, Infinity],
      [this.z, 0, depth],
      [this.size, this.within(-Infinity), this.within(Infinity)],
      [this.azimuth, -Infinity, Infinity],
      [this.polar, flattest, steepest],
    ];
    for (const [axis, min, max] of limits) if (axis.taken) axis.glide(min, max);
  }

  private get posed(): Axis[] {
    return [this.x, this.y, this.z, this.size, this.azimuth, this.polar];
  }

  // the user's hand takes the goal away, what moves glides out
  private take(): boolean {
    // without a size there is no picture to take hold of
    if (!this.screen.width) return false;
    if (!this.owned) return true;
    this.owned = false;
    for (const axis of this.posed) axis.glide();
    this.steered();
    return true;
  }

  // an angle set by hand stays as it is seen, no lamp moves it
  private keepAngle(): void {
    if (this.turned) return;
    this.turned = true;
    const seen = clamp(this.polar.value + this.dip.value, flattest, steepest);
    this.polar.goal += seen - this.polar.value;
    this.polar.value = seen;
    this.dip.goal = 0;
    this.dip.settle();
  }

  private reclaim(): void {
    this.repivot(null);
    this.gripped = null;
    for (const axis of this.posed) if (axis.taken) axis.glide();
    this.owned = true;
    this.turned = false;
    this.facing = null;
    this.aimGoals();
  }

  // moves the middle of the zoom without a change of speed
  private repivot(next: Point | null): void {
    const before = this.pivot;
    const speed = this.size.speed;
    const carried = (axis: Axis, pivot: number | undefined) =>
      pivot === undefined ? 0 : (axis.value - pivot) * speed;
    this.x.speed += carried(this.x, before?.x) - carried(this.x, next?.x);
    this.y.speed += carried(this.y, before ? 0 : undefined) - carried(this.y, next ? 0 : undefined);
    this.z.speed += carried(this.z, before?.z) - carried(this.z, next?.z);
    this.pivot = next;
  }

  private within(size: number): number {
    if (!this.screen.width) return size;
    const far = Math.max(furthest, this.reach(this.current) * 1.35);
    return clamp(size, Math.log(nearest * wide), Math.log(far * wide));
  }

  private freeSpace(): Free {
    return { ...this.screen, edges: this.edges };
  }

  private at(place: Place): At {
    const person = place.level === 'person' ? place.person : place.level === 'walk' ? ceoId : null;
    return {
      room: place.level === 'room' ? (rooms.find((room) => room.id === place.room) ?? null) : null,
      figure: person === null ? null : (this.figures?.figure(person) ?? null),
    };
  }

  private aimGoals(): void {
    if (!this.screen.width) return;
    const { top, right, bottom, left } = this.edges;
    this.shiftX.goal = (right - left) / 2;
    this.shiftY.goal = (bottom - top) / 2;

    const place = this.current;
    const at = this.at(place);
    const followed = follows(place) && at.figure !== null;
    this.aimDip();
    const resting = this.rests(at.figure);
    if (!this.owned && !followed) return;
    const shot = shotOf(this.id, place, this.freeSpace(), at);
    this.x.goal = shot.x;
    this.y.goal = shot.y;
    this.z.goal = shot.z;
    if (!this.owned) return;

    this.size.goal = Math.log(shot.distance * shot.spread);
    if (this.facing === null && (!follows(place) || followed)) {
      let usual = keepsAzimuth(this.id, place) && !this.unseen ? this.azimuth.value : shot.azimuth;
      // somebody looked at stays in the picture through a change of view
      if (this.kept !== null && this.keeps(this.kept, at)) usual = this.kept;
      const person = place.level === 'person' ? at.figure : null;
      this.face(person ? this.clearOf(person, shot, usual) : usual, person);
    } else if (place.level === 'person' && resting && this.movedOff(at.figure!)) {
      // chosen once so that it holds while they walk, looked at again where they stop
      const person = at.figure!;
      this.face(this.clearOf(person, shot, this.facing!), person);
    }
    this.azimuth.goal = this.facing ?? this.azimuth.value;
    this.polar.goal = shot.polar;
  }

  private face(azimuth: number, person: Stand | null): void {
    this.facing = nearestTurn(azimuth, this.azimuth.value);
    this.chosen = person && { x: person.x, z: person.z, yaw: person.yaw, seated: person.seated };
  }

  // nobody looked at is behind a wall
  private clearOf(person: Figure, shot: Lens, wanted: number): number {
    const head = { x: person.x, y: headHeight(person.seated), z: person.z };
    if (!hidden(head, wanted, shot)) return wanted;
    return clearAzimuth(head, shot, wanted, person.yaw);
  }

  private movedOff({ x, z, seated }: Stand): boolean {
    const from = this.chosen;
    if (!from) return true;
    return Math.hypot(x - from.x, z - from.z) > gone || Math.abs(seated - from.seated) > 0.5;
  }

  // whether somebody has stopped walking, sitting down and turning
  private rests(figure: Figure | null): boolean {
    const last = this.last;
    this.last = figure && { x: figure.x, z: figure.z, yaw: figure.yaw, seated: figure.seated };
    if (!figure || !last || figure.speed > 0) return false;
    if (figure.seated > 0 && figure.seated < 1) return false;
    const moved = Math.hypot(figure.x - last.x, figure.z - last.z);
    return moved < still && Math.abs(figure.yaw - last.yaw) < still;
  }

  private keeps(azimuth: number, { figure }: At): boolean {
    if (this.id === 'dots') return true;
    return figure !== null && Math.cos(azimuth - figure.yaw) > Math.cos(facesLens);
  }

  // lamps are in the way of a walk, and of the dotted room of the CEO
  private aimDip(): void {
    const place = this.current;
    const ceo = this.figures?.figure(ceoId);
    const watched =
      place.level === 'walk' ||
      (this.id === 'dots' &&
        place.level === 'room' &&
        ceo &&
        roomAt(ceo.x, ceo.z)?.id === place.room);
    if (!ceo || !watched || this.turned) {
      this.dip.goal = 0;
      return;
    }
    const head = { x: ceo.x, y: headHeight(ceo.seated), z: ceo.z };
    const distance = Math.exp(this.size.value) / spreads[this.id];
    this.dip.goal = duck(head, this.azimuth.value, {
      y: this.y.value,
      polar: this.polar.value,
      distance,
    });
  }

  private advance(move: (axis: Axis) => void, seconds: number): void {
    // what the finger rests on when the floor is first gripped, to see how a glide moves it
    const glides = ![this.size, this.azimuth, this.polar].some((axis) => axis.taken);
    const first = this.gripped && !this.x.taken && glides;
    const rested = first ? hit(this.three, this.screen, this.finger(), 0) : null;
    const before = this.size.value;
    for (const axis of [
      this.size,
      this.azimuth,
      this.polar,
      this.dip,
      this.y,
      this.shiftX,
      this.shiftY,
    ])
      move(axis);
    this.keepGrip(rested, seconds);
    move(this.x);
    move(this.z);
    this.zoomAboutPivot(Math.exp(this.size.value - before));
    this.write();
    const picture = [...Object.values(this.lens), this.shiftX.value, this.shiftY.value].join();
    this.moved = picture !== this.picture;
    this.picture = picture;
  }

  private zoomAboutPivot(factor: number): void {
    if (!this.pivot) return;
    this.x.scale(this.pivot.x, factor);
    this.y.scale(0, factor);
    this.z.scale(this.pivot.z, factor);
  }

  // moves the held floor so that the gripped point is under the finger again
  private keepGrip(rested: Point | null, seconds: number): void {
    if (!this.gripped) return;
    this.write();
    const x = this.x.held;
    const z = this.z.held;
    aim(this.probe, { ...this.lens, x, z }, this.screen, this.shift);
    const under = hit(this.probe, this.screen, this.finger(), 0);
    if (!under) return;
    const { point } = this.gripped.grip;
    const drift = (from: number, to: number) => (seconds > 0 ? (from - to) / seconds : 0);
    // a zoom may have left the middle beyond the floor, the grip leaves it there
    const within = (value: number, was: number, size: number) =>
      clamp(value, Math.min(0, was), Math.max(size, was));
    this.x.hold(
      within(x + point.x - under.x, x, floorSize.width),
      rested ? drift(rested.x, under.x) : 0,
    );
    this.z.hold(
      within(z + point.z - under.z, z, floorSize.depth),
      rested ? drift(rested.z, under.z) : 0,
    );
  }

  // where the grip is held on the screen, never closer to the horizon than allowed
  private finger(): ScreenPoint {
    const { grip, at } = this.gripped!;
    return { x: at.x, y: Math.max(at.y + grip.drop, this.highestRow()) };
  }

  private highestRow(): number {
    const down = Math.PI / 2 - this.lens.polar;
    const limit = Math.asin(Math.sin(down) / Math.sqrt(gripWorth));
    const focal = this.screen.height / (2 * this.lens.spread);
    return this.middle.y - focal * Math.tan(down - limit);
  }

  private get shift(): ScreenPoint {
    return { x: this.shiftX.value, y: this.shiftY.value };
  }

  private write(): void {
    const other = spreads[this.id === 'solid' ? 'dots' : 'solid'];
    const spread = other ** (1 - this.share) * spreads[this.id] ** this.share;
    Object.assign(this.lens, {
      x: this.x.value,
      y: this.y.value,
      z: this.z.value,
      distance: Math.exp(this.size.value) / spread,
      azimuth: this.azimuth.value,
      polar: this.polar.value + this.dip.value,
      spread,
    });
    aim(this.three, this.lens, this.screen, this.shift);
  }
}
