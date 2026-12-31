import {
  leastFree,
  type Cover,
  type MountStage,
  type StagePerson,
  type StageTarget,
} from '../stage';
import { drawDots, figureSize, type Figure } from './dots';
import { places, planRatio, walls, type Place } from './plan';

const margin = 24;
const tallest = 1.5;
const narrow = 560;

interface Seat {
  person: StagePerson;
  place: Place;
  button: HTMLButtonElement;
  name: HTMLSpanElement;
  doing: HTMLSpanElement;
}

export const mountPlaceholder: MountStage = (host, picked) => {
  const root = document.createElement('div');
  const canvas = document.createElement('canvas');
  root.style.cssText = 'position: relative; width: 100%; height: 100%; overflow: hidden';
  canvas.style.cssText = 'position: absolute; inset: 0; width: 100%; height: 100%';
  canvas.setAttribute('aria-hidden', 'true');
  root.append(canvas);
  host.append(root);

  const seats = new Map<string, Seat>();
  let edges: Cover = { top: 0, right: 0, bottom: 0, left: 0 };
  let looked: StageTarget | null = null;
  let resting = false;
  let drawn = '';

  const seatOf = ({ kind, id }: StageTarget) =>
    seats.get(id) ??
    (kind === 'desk' ? [...seats.values()].find((seat) => seat.place.role === id) : undefined);

  function plan(): DOMRect | null {
    const wide = root.clientWidth - edges.left - edges.right - 2 * margin;
    const high = root.clientHeight - edges.top - edges.bottom - 2 * margin;
    if (wide < leastFree || high < leastFree) return null;
    const height = Math.min(high, wide * tallest);
    const width = Math.min(wide, height * planRatio);
    return new DOMRect(
      Math.round(edges.left + margin + (wide - width) / 2),
      Math.round(edges.top + margin + (high - height) / 2),
      Math.round(width),
      Math.round(height),
    );
  }

  const boxOf = ({ x, y }: Place, area: DOMRect) =>
    new DOMRect(
      Math.round(area.x + x * area.width - figureSize.width / 2),
      Math.round(area.y + y * area.height - figureSize.height / 2),
      figureSize.width,
      figureSize.height,
    );

  function arrange(): void {
    const area = plan();
    const marked = looked && seatOf(looked);
    const figures: Figure[] = [];

    for (const seat of seats.values()) {
      const { button, doing, person, place } = seat;
      button.hidden = !area;
      if (!area) continue;
      const box = boxOf(place, area);
      figures.push({
        box,
        lit: person.activity !== 'free' && person.activity !== 'waiting',
        marked: seat === marked,
      });
      button.style.left = `${box.x + box.width / 2}px`;
      button.style.top = `${box.bottom + 4}px`;
      button.style.maxWidth = `${Math.round(area.width * 0.21)}px`;
      doing.classList.toggle('unseen', area.width < narrow);
    }

    if (resting) return;
    const scene = {
      width: root.clientWidth,
      height: root.clientHeight,
      ratio: devicePixelRatio,
      plan: area,
      figures,
    };
    const next = JSON.stringify(scene);
    if (next === drawn) return;
    drawn = next;
    drawDots(canvas, walls, scene);
  }

  function seat(person: StagePerson, place: Place): Seat {
    const button = document.createElement('button');
    button.type = 'button';
    button.id = `person-${person.id}`;
    button.style.cssText =
      'position: absolute; translate: -50% 0; display: grid; justify-items: center; ' +
      'padding: 0 var(--space-4); border-radius: var(--radius-4); background: var(--void); ' +
      'line-height: 1.35; text-align: center';
    const line = (style: string) => {
      const span = document.createElement('span');
      span.style.cssText = `max-width: 100%; ${style}`;
      return span;
    };
    const name = line('font-size: var(--text-12)');
    const doing = line(
      'font-size: var(--text-11); color: var(--mid); ' +
        'overflow: hidden; white-space: nowrap; text-overflow: ellipsis',
    );
    button.append(name, ' ', doing);
    button.addEventListener('click', () => picked({ kind: 'person', id: person.id }));
    root.append(button);
    return { person, place, button, name, doing };
  }

  // A role without a desk here takes one that is left over
  function placeFor(role: string, people: readonly StagePerson[]): Place | undefined {
    const taken = new Set([...seats.values()].map((seat) => seat.place));
    const wanted = new Set(people.map((person) => person.role));
    return (
      places.find((place) => place.role === role && !taken.has(place)) ??
      places.find((place) => !wanted.has(place.role) && !taken.has(place))
    );
  }

  const watcher = new ResizeObserver(arrange);
  watcher.observe(root);

  return {
    update(people) {
      for (const [id, { button }] of seats) {
        if (people.some((person) => person.id === id)) continue;
        button.remove();
        seats.delete(id);
      }
      for (const person of people) {
        let known = seats.get(person.id);
        if (!known) {
          const place = placeFor(person.role, people);
          if (!place) continue;
          known = seat(person, place);
          seats.set(person.id, known);
        }
        known.person = person;
        known.name.textContent = person.name;
        known.doing.textContent = person.doing;
      }
      arrange();
    },
    cover(next) {
      edges = next;
      arrange();
    },
    look(target) {
      looked = target;
      arrange();
    },
    where(target) {
      const known = seatOf(target);
      const area = plan();
      if (!known || !area) return null;
      const from = root.getBoundingClientRect();
      const box = boxOf(known.place, area);
      return new DOMRect(from.x + box.x, from.y + box.y, box.width, box.height);
    },
    pause(next) {
      resting = next;
      arrange();
    },
    destroy() {
      watcher.disconnect();
      root.remove();
    },
  };
};
