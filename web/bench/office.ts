import '../src/look/base.css';
import type { Display } from '../src/office/loop';
import { openOffice, type OpenOffice } from '../src/office/mount';
import type { Place, ViewId } from '../src/office/office';
import type { OfficeState } from '../src/office/state';
import { crowd, deskOf } from './crowd';
import type { Measure } from './main';

const step = 1000 / 60; // milliseconds of the office per frame
const settling = 200;
const patience = 30_000;

// frames only when asked, and a clock that stands, so the quality stays at the top
function byHand() {
  let time = 0;
  let due: ((time: number) => void) | null = null;
  const display: Display = {
    request: (frame) => ((due = frame), 1),
    cancel: () => (due = null),
    hidden: () => false,
    now: () => 0,
    watch: () => () => {},
  };
  const tick = () => {
    time += step;
    const frame = due;
    due = null;
    frame?.(time);
  };
  return { display, tick };
}

const pause = () => new Promise((done) => setTimeout(done, 10));

function placeOf(name: string): Place {
  if (name === 'overview' || name === 'floor' || name === 'walk') return { level: name };
  if (name === 'person') return { level: 'person', person: String(deskOf('allrounder')) };
  return { level: 'room', room: name };
}

// the eight of the template are the small company
const companyOf = (people: number): OfficeState =>
  people < crowd.people.length
    ? { ...crowd, people: crowd.people.filter(({ name }) => !name.startsWith('Person ')) }
    : crowd;

export class MountedOffice {
  readonly host = document.createElement('div');
  #office: OpenOffice | null = null;
  #tick = () => {};

  constructor(private readonly people: number) {
    Object.assign(this.host.style, { width: '100vw', height: '100vh' });
  }

  async measure(frames: number, view: ViewId, place: string): Promise<Measure> {
    const office = await this.#open();
    office.view(view);
    office.go(placeOf(place));
    // the camera arrives, the dots load in the background
    const until = performance.now() + (view === 'dots' ? 3000 : 0);
    for (let frame = 0; frame < settling || performance.now() < until; frame += 1) {
      this.#tick();
      await pause();
    }
    return this.#time(office, frames);
  }

  #time(office: OpenOffice, frames: number): Measure {
    const context = this.host.querySelector('canvas')!.getContext('webgl2')!;
    const pixel = new Uint8Array(4);
    let script = 0;
    const start = performance.now();
    for (let frame = 0; frame < frames; frame += 1) {
      const begin = performance.now();
      this.#tick();
      script += performance.now() - begin;
      context.readPixels(0, 0, 1, 1, context.RGBA, context.UNSIGNED_BYTE, pixel);
    }
    const { calls, triangles, points } = office.renderer!.info.render;
    const { memory } = performance as unknown as { memory: { usedJSHeapSize: number } };
    return {
      frame: (performance.now() - start) / frames,
      script: script / frames,
      calls,
      triangles,
      points,
      megabytes: memory.usedJSHeapSize / 1e6,
    };
  }

  async #open(): Promise<OpenOffice> {
    if (this.#office) return this.#office;
    const { display, tick } = byHand();
    let state: 'loading' | 'ready' | 'failed' = 'loading';
    const office = openOffice(
      this.host,
      {
        ready: () => (state = 'ready'),
        failed: () => (state = 'failed'),
        picked: () => {},
        moved: () => {},
        viewed: () => {},
        steered: () => {},
        nearby: () => {},
      },
      { view: 'solid', motion: true, streams: true, now: () => new Date() },
      { display },
    );
    office.update(companyOf(this.people));
    const until = performance.now() + patience;
    while ((state as string) === 'loading' && performance.now() < until) {
      tick();
      await pause();
    }
    if ((state as string) !== 'ready') throw new Error(`the office is ${state}`);
    this.#tick = tick;
    this.#office = office;
    return office;
  }
}
