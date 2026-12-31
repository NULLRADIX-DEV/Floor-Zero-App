<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { appear } from '../../motion/appear';
  import { notLoaded } from '../../parts/failures';
  import { loadedOnStart } from '../../parts/calls.svelte';
  import Loading from '../../parts/Loading.svelte';
  import Nothing from '../../parts/Nothing.svelte';
  import Apply from '../settings/Apply.svelte';
  import Account from './Account.svelte';
  import ApiKey from './ApiKey.svelte';
  import Usage from './Usage.svelte';
  import WarnAt from './WarnAt.svelte';

  const settings = loadedOnStart(() => live.call('settings.get', {}));

  const account = $derived([...live.section('accounts').values()][0]);

  let adds = $state(false);

  let sheet: HTMLElement;
  function closeNew(): void {
    adds = false;
    sheet.focus();
  }
</script>

<div class="accounts" tabindex="-1" bind:this={sheet}>
  {#if account}
    <Account {account} />
  {:else if adds}
    <div transition:appear>
      <Account account={null} onclose={closeNew} />
    </div>
  {:else}
    <Nothing
      text="Leg ein Claude-Konto an. Anmelden tust du dich selbst, Floor Zero sieht deine Zugangsdaten nie."
      action={{ text: 'Neues Konto', onclick: () => (adds = true) }}
    />
  {/if}
  {#if settings.value}
    <WarnAt device={settings.value.device} />
    <ApiKey
      isSet={settings.value.hasApiKey}
      onchange={(hasApiKey) => (settings.value = { ...settings.value!, hasApiKey })}
    />
  {:else if settings.problem}
    <Loading problem={notLoaded} onretry={settings.read} />
  {/if}

  <Usage />
  <Apply />
</div>

<style>
  .accounts {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-24);
  }
</style>
