import type { SaveOfficeRequest } from '../api/types.gen';
import { pace } from '../motion/pace';

const isSame = (a: SaveOfficeRequest, b: SaveOfficeRequest) =>
  a.style === b.style && a.messages === b.messages && a.volume === b.volume;

export class OfficeSaver {
  readonly #save: (request: SaveOfficeRequest) => Promise<unknown>;
  #stored: SaveOfficeRequest;
  #wanted: SaveOfficeRequest;
  #isChanged = false;
  #isSending = false;
  #isClosed = false;
  #pause: ReturnType<typeof setTimeout> | undefined;

  constructor(save: (request: SaveOfficeRequest) => Promise<unknown>, stored: SaveOfficeRequest) {
    this.#save = save;
    this.#stored = this.#wanted = stored;
  }

  change(part: Partial<SaveOfficeRequest>): void {
    this.#wanted = { ...this.#wanted, ...part };
    this.#isChanged = true;
    void this.#send();
  }

  close(): void {
    this.#isClosed = true;
    clearTimeout(this.#pause);
  }

  // only a change sends, so a failed state waits for the next one
  async #send(): Promise<void> {
    if (this.#isClosed || this.#isSending || this.#pause !== undefined || !this.#isChanged) return;
    this.#isChanged = false;
    const sent = this.#wanted;
    if (isSame(sent, this.#stored)) return;
    this.#isSending = true;
    this.#pause = setTimeout(() => {
      this.#pause = undefined;
      void this.#send();
    }, pace.saveEvery * 1000);
    try {
      await this.#save(sent);
      this.#stored = sent;
    } catch {
      // nothing is shown, the state simply counts as not stored
    }
    this.#isSending = false;
    void this.#send();
  }
}
