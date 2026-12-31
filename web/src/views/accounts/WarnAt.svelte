<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import type { DeviceSettings } from '../../api/types.gen';
  import Button from '../../parts/Button.svelte';
  import { action } from '../../parts/calls.svelte';
  import { failed, failures } from '../../parts/failures';
  import Field from '../../parts/Field.svelte';
  import { Refused } from '../../parts/late';
  import { readWarnAt, warnAtProblem } from '../../parts/readNumber';

  let { device }: { device: DeviceSettings } = $props();

  let stored = $state(untrack(() => String(device.warnAt)));
  let typed = $state(untrack(() => stored));
  let invalid = $state<string>();
  const saving = action(() => ({ key: 'warnAt', what: 'Warnschwelle nicht gespeichert' }));

  async function save(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    const warnAt = readWarnAt(typed);
    if (!warnAt) {
      invalid = warnAtProblem;
      return;
    }
    invalid = undefined;
    const sent = typed;
    await saving.run(async () => {
      // the group is saved as a whole, so take what is stored now
      const { device } = await live.call('settings.get', {});
      const answer = await live.call('settings.save', {
        person: null,
        projects: null,
        company: null,
        device: { ...device, warnAt },
      });
      invalid = answer.problems[0]?.text;
      if (invalid) throw new Refused(invalid);
      stored = sent;
    }, failed(failures.save));
  }
</script>

<form onsubmit={save} novalidate>
  <Field
    label="Warnen ab (Prozent)"
    bind:value={typed}
    hint="Ab dann bekommt das Konto einen Punkt."
    problem={invalid ?? saving.problem}
    inputmode="numeric"
    autocomplete="off"
  />
  {#if typed !== stored}
    <div><Button type="submit" busy={saving.busy}>Schwelle speichern</Button></div>
  {/if}
</form>

<style>
  form {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
  }
</style>
