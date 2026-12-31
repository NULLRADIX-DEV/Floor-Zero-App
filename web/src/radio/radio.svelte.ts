import { pace } from '../motion/pace';
import { stationOf, type Station } from './favourite';

export type RadioState = 'silent' | 'loading' | 'playing' | 'trouble';

export class Radio {
  state = $state<RadioState>('silent');
  heard = $state<string | null>(null);
  station = $state.raw<Station | null>(null);
  volume = $state(0.5);
  onvolume: ((volume: number) => void) | undefined;

  #audio: HTMLAudioElement | undefined;
  #attempt = 0;
  #patience: ReturnType<typeof setTimeout> | undefined;

  play(person: string): void {
    const station = stationOf(person);
    const goesOn = station === this.station && this.state !== 'trouble';
    this.heard = person;
    if (goesOn) return;
    this.station = station;
    this.#wait();
    const audio = (this.#audio ??= this.#create());
    const attempt = ++this.#attempt;
    audio.src = station.address;
    audio.play().catch(() => {
      // an earlier station gives up when the next one takes over
      if (attempt === this.#attempt) this.#settle('trouble');
    });
  }

  stop(): void {
    this.#release();
    this.heard = this.station = null;
    this.#settle('silent');
  }

  // what was stored, nothing to store again
  restore(volume: number): void {
    this.volume = volume;
    if (this.#audio) this.#audio.volume = volume;
  }

  turn(volume: number): void {
    this.restore(volume);
    this.onvolume?.(volume);
  }

  #wait(): void {
    this.#settle('loading');
    this.#patience = setTimeout(() => {
      // it must not start to sound after it was given up
      this.#release();
      this.#settle('trouble');
    }, pace.stationWait * 1000);
  }

  #settle(state: RadioState): void {
    clearTimeout(this.#patience);
    this.state = state;
  }

  #release(): void {
    this.#attempt += 1;
    this.#audio?.pause();
    this.#audio?.removeAttribute('src');
    this.#audio?.load();
  }

  #create(): HTMLAudioElement {
    const audio = new Audio();
    audio.volume = this.volume;
    audio.addEventListener('playing', () => this.#settle('playing'));
    audio.addEventListener('waiting', () => {
      if (this.state !== 'loading') this.#wait();
    });
    // paused from outside, with a key of the keyboard for example
    audio.addEventListener('pause', () => {
      if (audio.paused && !audio.ended && this.state === 'playing') this.stop();
    });
    // a radio never ends by itself
    for (const event of ['error', 'ended'])
      audio.addEventListener(event, () => this.#settle('trouble'));
    return audio;
  }
}

export const radio = new Radio();
