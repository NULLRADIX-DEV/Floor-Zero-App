<script lang="ts">
  import { untrack } from 'svelte';
  import { notLoaded } from '../../parts/failures';
  import Loading from '../../parts/Loading.svelte';
  import Apply from './Apply.svelte';
  import Company from './groups/Company.svelte';
  import Database from './groups/Database.svelte';
  import Device from './groups/Device.svelte';
  import Keys from './groups/Keys.svelte';
  import Person from './groups/Person.svelte';
  import Projects from './groups/Projects.svelte';
  import Standing from './groups/Standing.svelte';
  import Tools from './groups/Tools.svelte';
  import Setup from './Setup.svelte';
  import { settings } from './store.svelte';

  const needsSetup = $derived(settings.phase === 'needsSetup');
  const isSetup = $derived(settings.setup.running || settings.phase === 'needsUpdate');

  // also again when the database comes back
  $effect.pre(() => {
    void settings.phase;
    untrack(() => {
      if (needsSetup) settings.setup.running = true;
      void settings.load();
    });
  });
</script>

{#if isSetup}
  <Setup />
{:else if !settings.view}
  <Loading problem={settings.failed ? notLoaded : undefined} onretry={() => settings.load()} />
{:else}
  {#if settings.failed}
    <Loading problem={notLoaded} onretry={() => settings.load()} />
  {/if}
  <Projects />
  <Person />
  <Company />
  <Database />
  <Device />
  <Tools />
  <Standing />
  <Keys />
  <Apply />
{/if}
