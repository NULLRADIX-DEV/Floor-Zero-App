<script lang="ts">
  import { MediaQuery } from 'svelte/reactivity';
  import Field from '../../../parts/Field.svelte';
  import { failures } from '../../../parts/failures';
  import Say from '../../../parts/Say.svelte';
  import Switch from '../../../parts/Switch.svelte';
  import { problemAt } from '../problems';
  import { settings } from '../store.svelte';
  import GroupSave from './GroupSave.svelte';
  import Section from './Section.svelte';

  let { inSetup = false }: { inSetup?: boolean } = $props();

  const group = settings.device;
  const still = new MediaQuery('prefers-reduced-motion: reduce');
  const problem = (name: string) => problemAt(group.problems, `device.${name}`);
  let motionFailed = $state<string | null>(null);
</script>

<Section title="Dieses Gerät">
  <Switch
    label="Bewegung"
    hint={still.current && settings.motion
      ? 'Dein Windows hat Animationen aus. Floor Zero zeigt sie trotzdem.'
      : undefined}
    checked={settings.motion}
    onchange={async (event) =>
      (motionFailed = await settings.setMotion(event.currentTarget.checked))}
  />
  {#if motionFailed}<Say kind="trouble" text={motionFailed} />{/if}
  <Field
    label="Name dieses Geräts"
    autocomplete="off"
    bind:value={group.form.name}
    problem={problem('name')}
  />
  <Field
    label="Datei mit Hausregeln"
    autocomplete="off"
    spellcheck="false"
    placeholder="C:\work\regeln.md"
    hint="Leer lassen, wenn du keine hast."
    bind:value={group.form.houseRules}
    problem={problem('houseRules')}
  />
  <GroupSave {group} {inSetup} fields={['device.name', 'device.houseRules']} />
</Section>
