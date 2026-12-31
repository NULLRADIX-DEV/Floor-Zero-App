import { live } from '../../api/live.svelte';
import { failed, failures } from '../../parts/failures';
import type { FieldProblem } from '../../api/types.gen';

export interface Setup {
  account: string;
  added: string | null;
}

const refused = (text: string): FieldProblem[] => [{ field: 'accounts.name', entry: null, text }];

export class Accounts {
  problems = $state.raw<readonly FieldProblem[]>([]);
  busy = $state(false);
  #setup: Setup;
  #adding: Promise<boolean> | null = null;

  constructor(setup: Setup) {
    this.#setup = setup;
  }

  // the plain form of the first start, the view of the account does the rest
  add(): Promise<boolean> {
    this.#adding ??= this.#add().finally(() => (this.#adding = null));
    return this.#adding;
  }

  async #add(): Promise<boolean> {
    const name = this.#setup.account.trim();
    this.problems = name ? [] : refused('Bitte gib dem Konto einen Namen.');
    if (!name) return false;
    this.busy = true;
    try {
      const request = { id: null, name, folder: null, maxParallel: null };
      const answer = await live.call('accounts.save', request);
      this.problems = answer.problems.map((problem) => ({ ...problem, field: 'accounts.name' }));
      if (answer.problems.length) return false;
      this.#setup.added = name;
      if (this.#setup.account.trim() === name) this.#setup.account = '';
      return true;
    } catch (error) {
      this.problems = refused(failed(failures.save)(error));
      return false;
    } finally {
      this.busy = false;
    }
  }

  // true when there is an account
  async finish(): Promise<boolean> {
    if (this.#adding && !(await this.#adding)) return false;
    if (this.#setup.account.trim()) return this.add();
    const none = !this.#setup.added && !live.section('accounts').size;
    this.problems = none ? refused('Leg ein Konto an.') : [];
    return !none;
  }
}
