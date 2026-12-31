<script lang="ts">
  import { appear } from '../../../motion/appear';
  import Button from '../../../parts/Button.svelte';
  import ListField from '../../../parts/ListField.svelte';
  import Sign from '../../../parts/Sign.svelte';
  import { lineProblems } from '../problems';
  import { settings } from '../store.svelte';
  import GroupSave from './GroupSave.svelte';
  import Section from './Section.svelte';

  let { inSetup = false }: { inSetup?: boolean } = $props();

  const group = settings.projects;
  const usual = [
    { key: 'folders', name: 'folders', label: 'Ordner mit Projekten', placeholder: 'C:\\work' },
    { key: 'owners', name: 'owners', label: 'Eigene Namen bei GitHub', placeholder: 'acme' },
  ] as const;
  const rare = [
    {
      key: 'released',
      name: 'released',
      label: 'Einzeln erlaubt',
      placeholder: 'github.com/acme/tool',
      hint: 'Diese Projekte sind erlaubt, auch wenn ihr Besitzer oben fehlt.',
    },
    {
      key: 'blocked',
      name: 'blocked',
      label: 'Gesperrt',
      placeholder: 'github.com/acme/tool',
      hint: 'Diese Projekte, Server oder Ordner bleiben gesperrt, auch bei erlaubtem Besitzer.',
    },
    {
      key: 'words',
      name: 'blockedWords',
      label: 'Sperrwörter',
      placeholder: '',
      hint: 'Werkzeuge aus deinem Claude, in denen eines dieser Wörter vorkommt, übernimmt Floor Zero nicht.',
    },
  ] as const;
  const fields = [...usual, ...rare].map(({ name }) => `projects.${name}`);

  let unfolded = $state(false);
  // what has to be looked at is never folded away
  const forced = $derived(
    !group.form.confirmed ||
      rare.some(({ name }) => lineProblems(group.problems, `projects.${name}`).length > 0),
  );

  async function confirm(): Promise<void> {
    group.form.confirmed = true;
    if (!(await group.save())) group.form.confirmed = false;
  }
</script>

{#snippet field({
  key,
  name,
  label,
  placeholder,
  hint,
}: (typeof usual | typeof rare)[number] & { hint?: string })}
  <ListField
    {label}
    {placeholder}
    {hint}
    bind:value={group.form[key]}
    problem={lineProblems(group.problems, `projects.${name}`)}
  />
{/snippet}

<Section title="Projekte">
  {#each usual as list (list.key)}
    {@render field(list)}
  {/each}
  {#if !forced}
    <div class="fold">
      <Button tone="plain" aria-expanded={unfolded} onclick={() => (unfolded = !unfolded)}>
        <span class="pick">Ausnahmen und Sperren<Sign name="open" /></span>
      </Button>
    </div>
  {/if}
  {#if forced || unfolded}
    <div class="rare" in:appear>
      {#each rare as list (list.key)}
        {@render field(list)}
      {/each}
    </div>
  {/if}
  {#if !group.form.confirmed}
    <div class="unconfirmed">
      <p>
        Sieh die Sperrwörter durch und bestätige sie. Vorher übernimmt Floor Zero keine Werkzeuge
        aus deinem Claude.
      </p>
      <Button busy={group.busy} onclick={confirm}>Bestätigen</Button>
    </div>
  {/if}
  <GroupSave {group} {inSetup} {fields} />
</Section>

<style>
  .fold {
    margin-left: calc(var(--space-16) * -1);
  }

  .pick {
    display: flex;
    align-items: center;
    gap: var(--space-4);
  }

  .fold :global([aria-expanded='true'] svg) {
    rotate: 180deg;
  }

  .rare {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-16);
  }

  .unconfirmed {
    display: grid;
    justify-items: start;
    gap: var(--space-8);
  }

  p {
    color: var(--soft);
  }
</style>
