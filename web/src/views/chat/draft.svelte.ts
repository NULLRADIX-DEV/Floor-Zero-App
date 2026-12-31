import { maybeArrived, without } from '../../parts/outbox.svelte';

export interface Attachment {
  key: string;
  name: string;
  size: number;
  progress: number;
  id?: string;
  problem?: string;
  retry?: () => void;
  stop: () => void;
}

export class Draft {
  #text = $state('');
  projects = $state<string[]>([]);
  planFirst = $state(false);
  files = $state<Attachment[]>([]);
  problem = $state<string>();
  sending = $state(false);
  #taken = 0;
  // texts that came back, they stand first in the order they were written
  #back: { order: number; text: string }[] = [];
  // failed messages by id, unsure: they may have arrived
  #failed = new Map<string, { text: string; unsure: boolean }>();
  #forget: (id: string) => void;

  constructor(forget: (id: string) => void = () => {}) {
    this.#forget = forget;
  }

  get text(): string {
    return this.#text;
  }

  // emptied by hand, the same words later are a new message
  set text(value: string) {
    this.#text = value;
    this.emptied();
  }

  emptied(): void {
    if (this.text.trim() || this.files.length) return;
    for (const id of this.#failed.keys()) this.#forget(id);
    this.#failed.clear();
  }

  add(text: string): void {
    this.#text = [this.text, text].filter(Boolean).join('\n');
  }

  // the warning stays while it is true for a part of what stands there
  get doubt(): string | undefined {
    const isThere = [...this.#failed.values()].some(
      ({ text, unsure }) => unsure && without(this.text, text) !== undefined,
    );
    return isThere ? maybeArrived : undefined;
  }

  failed(id: string, text: string, problem: string): void {
    this.#failed.set(id, { text, unsure: problem === maybeArrived });
    this.problem = this.doubt ?? problem;
  }

  landed(id: string): void {
    this.#failed.delete(id);
  }

  get uploading(): boolean {
    return this.files.some((file) => !file.id && !file.problem);
  }

  take() {
    const taken = {
      order: ++this.#taken,
      text: this.text,
      projects: this.projects,
      planFirst: this.planFirst,
      files: this.files,
    };
    this.#text = '';
    this.projects = [];
    this.planFirst = false;
    this.files = [];
    this.problem = undefined;
    this.#back = [];
    return taken;
  }

  putBack({ order, text, projects, planFirst, files }: Taken): void {
    const back = text.trim();
    const ahead = this.#back
      .filter((one) => one.order < order)
      .map((one) => one.text)
      .join('\n');
    const isBehind = ahead && `${this.text}\n`.startsWith(`${ahead}\n`);
    const rest = isBehind ? this.text.slice(ahead.length + 1) : this.text;
    this.#text = [isBehind ? ahead : '', back, rest].filter(Boolean).join('\n');
    this.#back.push({ order, text: back });
    this.#back.sort((one, other) => one.order - other.order);
    // what was chosen since counts
    if (!this.projects.length) this.projects = projects;
    this.planFirst ||= planFirst;
    this.files = [...files, ...this.files];
  }
}

export type Taken = ReturnType<Draft['take']>;
