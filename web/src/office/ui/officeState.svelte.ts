import { layout, narrowWidth } from '../../frame/layout.svelte';
import { homeOf } from '../camera/levels';
import type { Gesture, Office, Place, ViewId } from '../office';

export interface Choice {
  view: ViewId;
  streams: boolean;
}

type Controlled = Pick<Office, 'go' | 'view' | 'streams' | 'act'>;

const roomSheet = 'room';

export class OfficeControls {
  view = $state<ViewId>('solid');
  streams = $state(true);
  place = $state.raw<Place>({ level: 'overview' });
  nearby = $state<string | null>(null);
  // how far the bar of the acts and its help reach up from the bottom
  reach = $state(0);
  onchange: ((choice: Choice) => void) | undefined;
  // the camera was taken by hand since it last got a place
  steered = false;

  #office: Controlled | null = null;

  get walking(): boolean {
    return this.place.level === 'walk';
  }

  connect(office: Controlled): () => void {
    this.#office = office;
    return () => {
      if (this.#office === office) this.#office = null;
    };
  }

  // what was stored, nothing to store again
  restore({ view, streams }: Choice): void {
    this.view = view;
    this.streams = streams;
    this.#office?.view(view);
    this.#office?.streams(streams);
  }

  choose(view: ViewId): void {
    if (view === this.view) return;
    this.view = view;
    this.#office?.view(view);
    this.#changed();
  }

  stream(on: boolean): void {
    if (on === this.streams) return;
    this.streams = on;
    this.#office?.streams(on);
    this.#changed();
  }

  go(place: Place, sheet?: boolean): void {
    this.#office?.go(place);
    this.moved(place, sheet);
  }

  steer(): void {
    this.steered = true;
  }

  act(gesture: Gesture): void {
    if (!this.walking) this.go({ level: 'walk' });
    this.#office?.act(gesture);
  }

  // from the room back to the list, the sheet stays
  leaveRoom(): void {
    const place = homeOf(this.view);
    this.place = place;
    this.#office?.go(place);
  }

  rooms(): void {
    layout.openPanel(roomSheet);
  }

  talk(person: string): void {
    layout.openTalk({ kind: 'person', id: person });
  }

  // the office tells what it did itself
  moved(place: Place, sheet?: boolean): void {
    this.steered = false;
    const left = this.place.level === 'room' && place.level !== 'room';
    // a room the office is in already does not open a closed sheet again
    const entered =
      place.level === 'room' && !(this.place.level === 'room' && this.place.room === place.room);
    this.place = place;
    if (place.level !== 'walk') this.nearby = null;
    if (place.level === 'room') {
      const asked = sheet ?? (entered && layout.width >= narrowWidth);
      // never in place of a sheet the CEO opened himself
      if (asked && (layout.sheet ?? roomSheet) === roomSheet) this.rooms();
    } else if (left && layout.sheet === roomSheet) layout.closeSheet();
  }

  viewed(view: ViewId): void {
    if (view === this.view) return;
    this.view = view;
    this.#changed();
  }

  meet(person: string | null): void {
    this.nearby = person;
  }

  #changed(): void {
    this.onchange?.({ view: this.view, streams: this.streams });
  }
}

export const officeControls = new OfficeControls();
