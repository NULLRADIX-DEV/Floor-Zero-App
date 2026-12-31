import { live } from '../api/live.svelte';
import { layout } from '../frame/layout.svelte';
import { homeOf } from '../office/camera/levels';
import { OfficeFeed } from '../office/feed/feed.svelte';
import type { MountOffice, OfficeKey, Place } from '../office/office';
import { ceoId } from '../office/state';
import { officeControls } from '../office/ui/officeState.svelte';
import { clock } from '../parts/clock';
import { withTried } from '../views/figure/draft.svelte';
import { leastFree, type Cover, type Stage, type StageTarget } from './stage';

export type LoadOffice = () => Promise<{ mountOffice: MountOffice }>;
export const loadOffice: LoadOffice = () => import('../office/mount');

export interface OfficeStage extends Omit<Stage, 'update'> {
  readonly keys: readonly OfficeKey[];
  motion(on: boolean): void;
}

export interface OfficeStageEvents {
  ready(): void;
  failed(): void;
  picked(target: StageTarget): void; // always a person of the company
}

// where the camera was before a talk took it
interface Before {
  place: Place;
  sheet: boolean;
  person: string;
}

export function openOfficeStage(
  mountOffice: MountOffice,
  host: HTMLElement,
  motion: boolean,
  events: OfficeStageEvents,
): OfficeStage {
  let before: Before | null = null;
  let edges: Cover = { top: 0, right: 0, bottom: 0, left: 0 };
  let isGone = false;

  const office = mountOffice(
    host,
    {
      ready: () => events.ready(),
      failed: () => events.failed(),
      picked: ({ id }) => {
        if (id !== ceoId) return events.picked({ kind: 'person', id });
        if (!officeControls.walking) officeControls.go({ level: 'person', person: id });
      },
      moved: (place) => officeControls.moved(place),
      viewed: (id) => officeControls.viewed(id),
      steered: () => officeControls.steer(),
      nearby: (id) => officeControls.meet(id),
    },
    {
      view: officeControls.view,
      streams: officeControls.streams,
      motion,
      now: () => new Date(),
    },
  );
  const disconnect = officeControls.connect(office);
  const feed = new OfficeFeed(
    live,
    () => clock.now,
    () => withTried(live.section('figures')),
  );
  const unfeed = feed.connect(office);

  const isFree = () =>
    host.clientWidth - edges.left - edges.right >= leastFree &&
    host.clientHeight - edges.top - edges.bottom >= leastFree;

  function follow(person: string): void {
    if (officeControls.walking && officeControls.nearby === person) return;
    const { place, view } = officeControls;
    if (place.level !== 'person') before = { place, sheet: layout.sheet === 'room', person };
    else before ??= { place: homeOf(view), sheet: false, person };
    before.person = person;
    officeControls.go({ level: 'person', person });
  }

  function goBack(): void {
    const back = before;
    before = null;
    if (!back || officeControls.steered) return;
    const { place, view } = officeControls;
    if (place.level !== 'person' || place.person !== back.person) return;
    // only the dotted view knows the floor as a place of its own
    const isLost = back.place.level === 'floor' && view === 'solid';
    officeControls.go(isLost ? homeOf(view) : back.place, back.sheet);
  }

  return {
    get keys() {
      return office.keys;
    },
    cover(next) {
      edges = next;
      if (isFree()) office.cover(next);
    },
    look: (target) => (target ? follow(target.id) : goBack()),
    where: (target) => (isFree() ? office.where(target) : null),
    motion: (on) => office.motion(on),
    pause: (resting) => office.pause(resting),
    destroy() {
      if (isGone) return;
      isGone = true;
      unfeed();
      disconnect();
      office.destroy();
      officeControls.moved({ level: 'overview' });
    },
  };
}
