<script lang="ts">
  import Check from '../../src/parts/Check.svelte';
  import Chips from '../../src/parts/Chips.svelte';
  import Field from '../../src/parts/Field.svelte';
  import ListField from '../../src/parts/ListField.svelte';
  import SecretField from '../../src/parts/SecretField.svelte';
  import Switch from '../../src/parts/Switch.svelte';

  let { isSet = false }: { isSet?: boolean } = $props();

  let values = $state({
    name: '',
    reason: '',
    folders: ['C:\\work'],
    secret: null as string | null,
    plan: false,
    motion: false,
    kind: 'all',
    projects: [] as string[],
  });

  const kinds = [
    { value: 'all', text: 'Alles' },
    { value: 'messages', text: 'Nachrichten' },
    { value: 'work', text: 'Arbeit' },
  ];
  const projects = [
    { value: 'shop', text: 'acme/shop' },
    { value: 'docs', text: 'acme/docs' },
  ];
</script>

<Field label="Name" bind:value={values.name} />
<Field label="Grund" grows bind:value={values.reason} />
<ListField label="Ordner" bind:value={values.folders} />
<SecretField label="Passwort" {isSet} bind:value={values.secret} />
<Check label="Erst planen" bind:checked={values.plan} />
<Switch label="Bewegung" bind:checked={values.motion} />
<Chips label="Art" options={kinds} bind:chosen={values.kind} />
<Chips label="Projekte" options={projects} bind:chosen={values.projects} />
<output>{JSON.stringify(values)}</output>
