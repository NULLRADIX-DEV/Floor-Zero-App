import { live } from '../../api/live.svelte';
import type { SettingsView } from '../../api/types.gen';
import { setMotion } from '../../motion/timing';
import { failed, failures } from '../../parts/failures';
import { Accounts } from './accounts.svelte';
import { Connection } from './connection.svelte';
import * as forms from './forms';
import { Group } from './group.svelte';

export class Settings {
  view = $state.raw<SettingsView | null>(null);
  failed = $state<string | null>(null);
  // the four steps of the first start, they stay open until the last one is done
  setup = $state({ running: false, step: 0, account: '', added: null as string | null });

  #asked = 0;
  #saves = 0;

  #onsaved = () => this.#saves++;

  person = new Group(forms.person.start, forms.person.check, this.#onsaved);
  projects = new Group(forms.projects.start, forms.projects.check, this.#onsaved);
  company = new Group(forms.company.start, forms.company.check, this.#onsaved);
  device = new Group(
    forms.device.start,
    (form) => forms.device.check(form, this.view!.device.warnAt),
    this.#onsaved,
  );
  connection = new Connection(this.#onsaved, () => void this.load());
  accounts = new Accounts(this.setup);

  #host = $derived([...live.section('host').values()][0]);
  // the switch moves at once, the host only confirms
  motion = $derived(this.#host?.motion ?? true);

  // derived, so that other news of the host does not load anew
  phase = $derived(this.#host?.phase);

  async load(): Promise<void> {
    const mine = ++this.#asked;
    const saves = this.#saves;
    this.failed = null;
    try {
      const view = await live.call('settings.get', {});
      if (mine !== this.#asked) return;
      // asked before a save, so it may still hold the old values
      if (saves !== this.#saves) return this.load();
      this.view = view;
      this.person.take(forms.person.from(view));
      this.projects.take(forms.projects.from(view));
      this.company.take(forms.company.from(view));
      this.device.take(forms.device.from(view));
      this.connection.take(view.database);
    } catch (error) {
      if (mine === this.#asked) this.failed = (error as Error).message;
    }
  }

  async setMotion(on: boolean): Promise<string | null> {
    this.motion = on;
    setMotion(on);
    try {
      await live.call('settings.motion', { on });
      return null;
    } catch (error) {
      this.motion = !on;
      setMotion(!on);
      return failed(failures.save)(error);
    }
  }
}

export let settings = new Settings();

export function resetSettings(): void {
  settings = new Settings();
}
