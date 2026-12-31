import { CallProblem } from '../../api/call';
import { live } from '../../api/live.svelte';
import type {
  ConnectAnswer,
  ConnectionDraft,
  DatabaseSettings,
  FieldProblem,
} from '../../api/types.gen';
import { failed, failures } from '../../parts/failures';
import { readNumber } from '../../parts/readNumber';

const notChecked = 'Nicht geprüft. Versuch es noch einmal.';

type Name = 'server' | 'port' | 'name' | 'user';

export class Connection {
  form = $state({ server: '', port: '', name: '', user: '' });
  companyId = $state<string | null>(null);
  problems = $state.raw<readonly FieldProblem[]>([]);
  answer = $state.raw<ConnectAnswer | null>(null);
  failed = $state<string | null>(null);
  busy = $state<'check' | 'prepare' | null>(null);
  changedSince = $state(false);

  // null keeps the stored one, it never leaves this object except to the host
  #password = $state<string | null>(null);
  // null while it is not known what the host has stored
  #stored = $state.raw<DatabaseSettings | null>(null);
  #typed = false;
  #onstored: () => void;
  #onunknown: () => void;

  constructor(onstored: () => void, onunknown: () => void) {
    this.#onstored = onstored;
    this.#onunknown = onunknown;
  }

  get password(): string | null {
    return this.#password;
  }

  set password(typed: string | null) {
    this.#password = typed;
    this.answer = null;
  }

  // a stored password belongs to server, port and user together
  get sameLogin(): boolean {
    const { server, port, user } = this.form;
    const stored = this.#stored;
    return server === stored?.server && readNumber(port) === stored.port && user === stored.user;
  }

  get hasPassword(): boolean {
    return (this.#stored?.hasPassword ?? false) && this.sameLogin;
  }

  // whether saving would change anything
  get changed(): boolean {
    const stored = this.#stored;
    if (!stored || this.#password !== null || this.companyId !== null) return true;
    return this.form.name !== stored.name || !this.sameLogin;
  }

  take(stored: DatabaseSettings): void {
    this.#stored = stored;
    if (this.#typed || this.#password) return;
    const { server, port, name, user } = stored;
    const form = { server, port: String(port), name, user };
    if (JSON.stringify(form) === JSON.stringify(this.form)) return;
    this.form = form;
    this.#password = null;
    this.companyId = null;
    this.answer = null;
  }

  edit(field: Name, value: string): void {
    this.form[field] = value;
    this.#typed = true;
    this.answer = null;
    if (field !== 'user') this.companyId = null;
    if (field !== 'name') this.#password = null;
  }

  forgetPassword(): void {
    this.#password = null;
  }

  check(): Promise<boolean> {
    return this.#send('check');
  }

  // true when the connection is stored as the form shows it
  prepare(): Promise<boolean> {
    return this.#send('prepare');
  }

  async #send(kind: 'check' | 'prepare'): Promise<boolean> {
    if (this.busy) return false;
    this.failed = null;
    this.answer = null;
    this.changedSince = false;
    const port = readNumber(this.form.port);
    if (!port || port > 65535) {
      const text = 'Bitte eine Zahl eingeben, zum Beispiel 3306.';
      this.problems = [{ field: 'database.port', entry: null, text }];
      return false;
    }
    this.problems = [];

    const draft: ConnectionDraft = {
      ...this.form,
      port,
      // a stored password only ever goes to the login it was stored for
      password: this.#password ?? (this.sameLogin ? null : ''),
      companyId: this.companyId,
    };
    const asked = this.#asked();
    const typed = this.#password;
    this.busy = kind;
    try {
      const call = kind === 'check' ? 'settings.connect' : 'settings.prepare';
      const answer = await live.call(call, draft);
      const stillAsked = asked === this.#asked();
      if (stillAsked) {
        this.answer = answer;
        this.problems = answer.problems;
      }
      if (!answer.saved || kind === 'check') return false;
      this.#keep(draft, stillAsked);
      this.changedSince = !stillAsked;
      this.#onstored();
      return stillAsked;
    } catch (error) {
      const say = kind === 'prepare' ? failures.save : notChecked;
      if (kind === 'prepare' || asked === this.#asked()) this.failed = failed(say)(error);
      if (kind === 'prepare' && !(error instanceof CallProblem && error.code === 'refused'))
        this.#forgetStored(typed);
      return false;
    } finally {
      this.busy = null;
    }
  }

  // it may have been stored or not, so the password has to be typed anew
  #forgetStored(sent: string | null): void {
    this.#stored = null;
    if (this.#password === sent) this.#password = null;
    this.#onunknown();
  }

  #asked(): string {
    return JSON.stringify([this.form, this.#password, this.companyId]);
  }

  // what was typed since stays, only an unchanged form gives up its password
  #keep({ server, port, name, user, password }: ConnectionDraft, unchanged: boolean): void {
    const hasPassword = password === null ? (this.#stored?.hasPassword ?? false) : password !== '';
    this.#stored = { server, port, name, user, hasPassword };
    if (unchanged) {
      this.#typed = false;
      this.#password = null;
    }
  }
}
