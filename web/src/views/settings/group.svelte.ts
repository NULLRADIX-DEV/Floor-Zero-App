import type { FieldProblem, SettingsDraft } from '../../api/types.gen';
import { live } from '../../api/live.svelte';
import { failed, failures } from '../../parts/failures';

export type Checked = Partial<SettingsDraft> | FieldProblem[];

const nothing: SettingsDraft = { person: null, projects: null, company: null, device: null };

// One group of the settings: what is typed, kept until the window closes
export interface Saving {
  readonly problems: readonly FieldProblem[];
  readonly failed: string | null;
  readonly busy: boolean;
  readonly saved: boolean;
  readonly dirty: boolean;
  save(): Promise<boolean>;
}

export class Group<Form extends object> implements Saving {
  form = $state() as Form;
  problems = $state.raw<readonly FieldProblem[]>([]);
  failed = $state<string | null>(null);
  busy = $state(false);
  saved = $state(false);

  #stored = $state('');
  #check: (form: Form) => Checked;
  #onsaved: () => void;
  #saving: Promise<boolean> | null = null;

  constructor(start: Form, check: (form: Form) => Checked, onsaved: () => void) {
    this.#check = check;
    this.#onsaved = onsaved;
    this.form = start;
    this.#stored = JSON.stringify(start);
  }

  get dirty(): boolean {
    return JSON.stringify(this.form) !== this.#stored;
  }

  // what was typed and not saved wins over what the host says
  take(form: Form): void {
    if (!this.dirty) this.form = form;
    this.#stored = JSON.stringify(form);
  }

  // one at a time, a second press waits and only sends what the first did not
  async save(): Promise<boolean> {
    if (this.#saving) {
      const stored = await this.#saving;
      return stored && this.dirty ? this.save() : stored;
    }
    this.#saving = this.#save().finally(() => (this.#saving = null));
    return this.#saving;
  }

  async #save(): Promise<boolean> {
    const sent = JSON.stringify(this.form);
    const checked = this.#check(this.form);
    this.failed = null;
    this.saved = false;
    this.problems = Array.isArray(checked) ? checked : [];
    if (Array.isArray(checked)) return false;

    this.busy = true;
    try {
      const answer = await live.call('settings.save', { ...nothing, ...checked });
      this.problems = answer.problems;
      if (answer.problems.length) return false;
      this.#stored = sent;
      this.saved = true;
      this.#onsaved();
      return true;
    } catch (error) {
      this.failed = failed(failures.save)(error);
      return false;
    } finally {
      this.busy = false;
    }
  }
}
