<script lang="ts">
  import Field from '../../../parts/Field.svelte';
  import { problemAt } from '../problems';
  import { settings } from '../store.svelte';
  import GroupSave from './GroupSave.svelte';
  import Section from './Section.svelte';

  let { inSetup = false }: { inSetup?: boolean } = $props();

  const group = settings.person;
</script>

<Section title="Änderungen im Namen von">
  <Field
    label="Name"
    autocomplete="off"
    bind:value={group.form.name}
    problem={problemAt(group.problems, 'person.name')}
  />
  <Field
    label="Mail"
    autocomplete="off"
    spellcheck="false"
    placeholder="ada@example.org"
    bind:value={group.form.mail}
    problem={problemAt(group.problems, 'person.mail')}
  />
  <GroupSave {group} {inSetup} fields={['person.name', 'person.mail']} />
</Section>
