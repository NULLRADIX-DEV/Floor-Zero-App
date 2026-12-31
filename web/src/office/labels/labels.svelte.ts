import type { Attachment } from 'svelte/attachments';
import { SvelteMap } from 'svelte/reactivity';
import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { timing } from '../../motion/timing';
import { roomAt, rooms } from '../floor/rooms';
import type { RoomId } from '../floor/shapes';
import type { Edges, Place, ViewId } from '../office';
import type { Company, Figure } from '../sim/shapes';
import { ceoId, type OfficeState } from '../state';
import { headOf, inSight, overHead, roomCorner, type Project } from './anchors';
import { arrange, type Placed } from './arrange';
import { shiftOf, type LabelBox } from './boxes';
import { Calm } from './calm';
import { deskPlace } from './deskPlace';
import { headBoxes } from './heads';
import { Memory } from './memory';
import { atOnce, type Last, type Now } from './place';
import { isFar, isUnasked, rankOfPerson, rankOfRoom } from './rank';
import type { Rect, Size } from './rects';
import { shapeOf, type Shape } from './shape';
import { bubble, type Named } from './words';

export interface LabelView {
  id: ViewId;
  place: Place;
  width: number;
  height: number;
  edges: Edges;
  hovered: string | null; // the figure under the pointer
  seconds: number; // since the last step
  motion: boolean;
}

export interface Picks {
  person(id: string): void;
  room(id: RoomId): void;
}

interface Tag {
  node: HTMLElement;
  width: number;
  height: number;
  narrow: number; // width without the work
  work: Size; // of the line that tells it
  bubble: (Size & { node: Element }) | null;
  memory: Memory;
  x: number; // of the anchor
  y: number;
  push: { x: number; y: number }; // into the picture
  anchor: { x: number; y: number } | null; // of the last step
  lift: Spring;
  side: Spring;
}

// pixels, names close to the head and larger when the picture is close
const gapPerMetre = 0.06;
const gaps = { least: 1, most: 8 };
const near = { from: 55, until: 45 };
const highestLift = 50; // a box with name and work
const roomLine = 4;
const sides = 18; // of a slim box, left and right of the line
const holds = 3; // rests a name stays shown or hidden

const ceo: Named = {
  id: ceoId,
  role: ceoId,
  team: '',
  name: 'Du',
  title: '',
  doing: '',
  hand: false,
};
const placeOf = ({ role, team }: Named) => deskPlace(role, team);

export const roomKey = (id: RoomId) => `room:${id}`;

export class Labels {
  people = $state.raw<readonly Named[]>([]);
  readonly speech = new SvelteMap<string, string>();
  stale = true; // a step would change the picture
  private still = false; // nothing is held back without motion
  private reshaped = false; // a box changed its shape in this step

  private readonly tags = new Map<string, Tag>();
  private readonly calm = new Calm();
  private readonly attachments = new Map<string, Attachment<HTMLElement>>();
  private focused: string | null = null;
  private pointed: string | null = null;
  private sizes: ResizeObserver | null = null;

  constructor(readonly picks: Picks) {}

  update({ people }: OfficeState): void {
    this.people = [ceo, ...people].sort(
      (a, b) => placeOf(a).order - placeOf(b).order || a.name.localeCompare(b.name),
    );
    this.stale = true;
  }

  // the same function for the same key, a new one would mount the tag anew
  tag(key: string): Attachment<HTMLElement> {
    let attachment = this.attachments.get(key);
    if (!attachment) {
      attachment = (node) => this.mount(key, node);
      this.attachments.set(key, attachment);
    }
    return attachment;
  }

  focus(key: string | null): void {
    this.focused = key;
    this.stale = true;
  }

  point(key: string | null): void {
    this.pointed = key;
    this.stale = true;
  }

  // the next or former person of the same room
  walk(id: string, by: 1 | -1): void {
    const from = this.people.find((person) => person.id === id);
    if (!from) return;
    const same = this.people.filter((person) => placeOf(person).room === placeOf(from).room);
    const next = same[(same.indexOf(from) + by + same.length) % same.length]!;
    this.tags.get(next.id)?.node.focus();
  }

  // the bubble of a person, measured apart from its name
  bubbleOf(key: string): Attachment<HTMLElement> {
    return (node) => {
      const tag = this.tags.get(key);
      if (!tag) return;
      tag.bubble = { node, width: 0, height: 0 };
      this.observer().observe(node, { box: 'border-box' });
      return () => {
        this.sizes?.unobserve(node);
        tag.bubble = null;
      };
    };
  }

  step(company: Company, project: Project, view: LabelView): void {
    this.stale = false;
    // without motion nothing is held back, a name is where a fresh look would put it
    this.still = !view.motion || timing().quick === 0;
    const still = this.still;
    const { edges, width, height, seconds } = view;
    const free = {
      left: edges.left,
      top: edges.top,
      right: width - edges.right,
      bottom: height - edges.bottom,
    };
    const rested = this.calm.rests;
    this.reshaped = false;
    this.calm.head(JSON.stringify(view.place));
    const boxes = [
      ...this.roomBoxes(project, view, free),
      ...this.personBoxes(company, project, view, free),
    ];
    const last = new Map<string, Last>();
    for (const box of boxes) {
      const tag = this.tags.get(box.id)!;
      tag.memory.tick(seconds);
      const was = tag.memory.last;
      if (was && !still) last.set(box.id, was);
      box.drift = this.driftOf(box, still ? 0 : seconds);
      // nobody knows where one stands whose anchor is gone
      box.from = !still && this.seen(tag) && (box.x || box.y) ? this.drawnShift(tag) : undefined;
    }
    const drifts = boxes.filter(({ x, y }) => x || y).map((box) => box.drift!);
    // nobody comes before the boxes that stand have their new size
    const calm = this.calm.step(drifts, seconds, pace.labelRest) && rested && !this.reshaped;
    const now: Now = still
      ? atOnce
      : {
          // a fading name is all but unread after half its time
          stay: timing().quick / 2000,
          come: pace.labelRest * holds,
          hold: pace.labelRest * holds,
          calm,
        };
    const heads = headBoxes(company.figures, project);
    const face = view.place.level === 'person' ? view.place.person : null;
    for (const head of heads) head.kept = head.owner === face;
    const placed = arrange(boxes, heads, free, last, now);
    placed.forEach((one, index) => this.move(boxes[index]!, one, seconds));
  }

  private mount(key: string, node: HTMLElement): () => void {
    const tag: Tag = {
      node,
      width: 0,
      height: 0,
      narrow: 0,
      work: { width: 0, height: 0 },
      bubble: null,
      memory: new Memory(),
      x: 0,
      y: 0,
      push: { x: 0, y: 0 },
      anchor: null,
      lift: { value: 0, speed: 0 },
      side: { value: 0, speed: 0 },
    };
    this.tags.set(key, tag);
    const sizes = this.observer();
    const work = node.querySelector('.doing');
    const watched = work ? [node, work] : [node];
    for (const one of watched) sizes.observe(one, { box: 'border-box' });

    return () => {
      for (const one of watched) sizes.unobserve(one);
      this.tags.delete(key);
      this.attachments.delete(key);
      this.speech.delete(key);
    };
  }

  private observer(): ResizeObserver {
    return (this.sizes ??= new ResizeObserver((entries) => this.measure(entries)));
  }

  private seen({ memory }: Tag): boolean {
    return memory.away < timing().quick / 2000;
  }

  private drawnShift({ lift, side, push }: Tag) {
    return { side: side.value + push.x, up: lift.value - push.y };
  }

  // pixels per second
  private driftOf({ id, x, y }: LabelBox, seconds: number): { x: number; y: number } {
    const tag = this.tags.get(id)!;
    const was = tag.anchor;
    tag.anchor = { x, y };
    if (!was || !seconds) return { x: 0, y: 0 };
    return { x: (x - was.x) / seconds, y: (y - was.y) / seconds };
  }

  // behind the camera only the focused one is kept, at the lower edge
  private anchorOf(point: ReturnType<Project>, focused: boolean, free: Rect) {
    if (inSight(point)) return point;
    return focused ? { x: (free.left + free.right) / 2, y: free.bottom, depth: 0 } : null;
  }

  private roomBoxes(project: Project, { id, place }: LabelView, free: Rect): LabelBox[] {
    const fromAbove = place.level === 'overview' || place.level === 'floor';
    return rooms.flatMap((room) => {
      const key = roomKey(room.id);
      const tag = this.tags.get(key);
      if (!tag?.width) return [];
      const focused = this.focused === key;
      const corner = this.anchorOf(roomCorner(room, project, id), focused, free);
      return {
        id: key,
        width: tag.width,
        height: tag.height,
        rank: corner ? rankOfRoom(focused, fromAbove) : -1,
        x: corner ? corner.x + tag.width / 2 : 0,
        y: corner ? corner.y - roomLine : 0,
        lift: 0,
        avoids: false,
      };
    });
  }

  private personBoxes(company: Company, project: Project, view: LabelView, free: Rect): LabelBox[] {
    const { place } = view;
    const afar = place.level === 'overview' || place.level === 'floor';
    const walker = company.figure(ceoId);

    return this.people.flatMap(({ id, role, hand }) => {
      const tag = this.tags.get(id);
      const figure = company.figure(id);
      const focused = this.focused === id;
      const hovered = view.hovered === id || this.pointed === id;
      const lookedAt = hovered || focused;
      if (figure) this.hear(id, bubble(figure.speech, afar && !lookedAt && id !== ceoId));
      if (!tag) return [];

      const head = figure ? headOf(figure, project) : null;
      const anchor = head ? this.anchorOf(head, focused, free) : null;
      const chosen = place.level === 'person' && place.person === id;
      const speaking = !!figure?.speech;
      const asked = rankOfPerson({
        id,
        role,
        hand,
        speaking,
        hovered,
        focused,
        chosen,
        elsewhere:
          place.level === 'room' && !!figure && roomAt(figure.x, figure.z)?.id !== place.room,
        unasked: !!figure && isUnasked(place, { speaking, hand }, figure, walker),
      });
      const rank = anchor ? asked : -1;
      const metre = figure && head && inSight(head) ? this.metreAt(figure, head, project) : 0;
      // boxes keep their size while the camera moves, and a name on its way out
      const settled = this.calm.rests || !tag.memory.shown || lookedAt || chosen;
      if (rank >= 0 && settled) {
        const far = !!figure && isFar(place, figure, walker);
        const look = id === ceoId ? 'bare' : shapeOf(place, lookedAt || chosen, far);
        this.dress(tag.node, look, metre);
      }
      if (!tag.width) return [];
      const gap = metre && Math.min(gaps.most, Math.max(gaps.least, metre * gapPerMetre));

      const size = this.sizesOf(tag);
      const balloon = tag.bubble?.width ? tag.bubble : undefined;

      return {
        id,
        ...size,
        rank,
        x: anchor?.x ?? 0,
        y: anchor ? anchor.y - gap : 0,
        lift: Math.min(size.height, highestLift) + 3,
        avoids: true,
        speech: balloon,
      };
    });
  }

  // the box without the work and, where it can be had, the one with it
  private sizesOf({ node, width, height, narrow, work, memory }: Tag): Size & { more?: Size } {
    const slim = node.classList.contains('slim');
    const tells = slim && memory.told;
    // where the work takes the place of the wait, the box grows no line
    const added = node.querySelector('.ask') ? 0 : work.height;
    // only the line makes a told box wider, anything else does so without it too
    const plain = {
      width: tells && width <= work.width + sides ? narrow : width,
      height: tells ? height - added : height,
    };
    if (!slim || !work.width) return plain;
    return {
      ...plain,
      more: {
        width: Math.max(plain.width, work.width + sides),
        height: plain.height + added,
      },
    };
  }

  // pixels per metre where the head is
  private metreAt(figure: Figure, head: ReturnType<Project>, project: Project): number {
    const point = overHead(figure);
    return Math.abs(project({ ...point, y: point.y - 1 }).y - head.y);
  }

  private dress(node: HTMLElement, look: Shape, metre: number): void {
    const was = node.className;
    this.shape(node, look, metre);
    if (node.className !== was) this.reshaped = this.stale = true;
  }

  private shape(node: HTMLElement, look: Shape, metre: number): void {
    node.classList.toggle('full', look === 'full');
    node.classList.toggle('slim', look === 'slim');
    if (!metre) return;
    const close = node.classList.contains('near') ? metre > near.until : metre > near.from;
    node.classList.toggle('near', close);
  }

  private hear(id: string, heard: string): void {
    if ((this.speech.get(id) ?? '') === heard) return;
    if (heard) this.speech.set(id, heard);
    else this.speech.delete(id);
  }

  private move(box: LabelBox, placed: Placed, seconds: number): void {
    const tag = this.tags.get(box.id)!;
    const still = this.still;
    // one that fades stays as it looks
    const fresh = still || (!tag.memory.shown && !this.seen(tag));
    const { shown, told, waits, bubble } = placed;

    if (tag.memory.shown !== shown) tag.node.classList.toggle('shown', shown);
    if (shown) {
      tag.node.classList.toggle('told', told);
      tag.node.classList.toggle('mute', !bubble);
      if (bubble) {
        tag.node.style.setProperty('--shift', `${Math.round(bubble.x)}px`);
        tag.node.style.setProperty('--raise', `${Math.round(bubble.raise)}px`);
      }
    }
    tag.memory.take(placed, box.rank >= 0);
    // whoever changed a moment ago may still be held back
    if (!still && tag.memory.age < pace.labelRest * holds) this.stale = true;
    // no place to follow: it fades where it was
    if (!shown && box.rank < 0 && box.x === 0 && box.y === 0) return;

    const goal = shiftOf(box, placed);
    if (shown) tag.push = placed.push;
    for (const [spring, to] of [
      [tag.lift, goal.up],
      [tag.side, goal.side],
    ] as const) {
      if (fresh) settle(spring, shown ? to : 0);
      else if (waits || !shown) settle(spring, spring.value);
      else pull(spring, to, pace.labelRate, seconds);
      if (!shown) continue;
      if (Math.abs(spring.value - to) < 0.5 && Math.abs(spring.speed) < 5) settle(spring, to);
      else this.stale = true;
    }

    tag.x = box.x;
    tag.y = box.y;
    this.draw(tag);
  }

  private draw({ node, x, y, width, height, push, lift, side }: Tag): void {
    const left = Math.round(x + push.x + side.value - width / 2);
    const top = Math.round(y + push.y - lift.value - height);
    const transform = `translate(${left}px, ${top}px)`;
    if (node.style.transform !== transform) node.style.transform = transform;
    // the thread down to where the name belongs
    const thread = `${Math.max(0, Math.round(lift.value))}px`;
    if (node.style.getPropertyValue('--lift') !== thread) node.style.setProperty('--lift', thread);
    const slid = `${Math.round(side.value)}px`;
    if (node.style.getPropertyValue('--slide') !== slid) node.style.setProperty('--slide', slid);
  }

  // runs before painting, so a new size never shows at the old corner
  private measure(entries: ResizeObserverEntry[]): void {
    for (const { target, borderBoxSize } of entries) {
      const tag = [...this.tags.values()].find(({ node }) => node.contains(target));
      if (!tag) continue;
      const size = { width: borderBoxSize[0]!.inlineSize, height: borderBoxSize[0]!.blockSize };
      if (tag.bubble?.node === target) {
        Object.assign(tag.bubble, size);
        continue;
      }
      if (target !== tag.node) {
        tag.work = size;
        continue;
      }
      // the name stays where it is read and glides up from there
      if (tag.memory.shown && !this.still) tag.lift.value -= size.height - tag.height;
      tag.width = size.width;
      tag.height = size.height;
      if (!tag.node.classList.contains('told')) tag.narrow = size.width;
      // one that fades is still seen
      if (tag.memory.last) this.draw(tag);
    }
    this.stale = true;
  }
}
