<script lang="ts">
  import { live } from '../../../api/live.svelte';
  import Copy from '../../../parts/Copy.svelte';
  import Button from '../../../parts/Button.svelte';
  import Field from '../../../parts/Field.svelte';
  import { problemAt } from '../problems';
  import { settings } from '../store.svelte';

  const accounts = settings.accounts;
  const known = $derived([...live.section('accounts').values()][0]);
</script>

<p class="soft">
  Leg ein Claude-Konto an. Anmelden tust du dich selbst, Floor Zero sieht deine Zugangsdaten nie.
</p>
{#if known}
  <div class="account">
    <span>{known.name}</span>
    <Copy text={known.signInCommand} />
  </div>
{:else if settings.setup.added}
  <p>{settings.setup.added} ist angelegt.</p>
{:else}
  <Field
    label="Name des Kontos"
    autocomplete="off"
    placeholder="Konto 1"
    bind:value={settings.setup.account}
    problem={problemAt(accounts.problems, 'accounts.name')}
    onkeydown={(event) => {
      if (event.key === 'Enter' && !event.repeat && !event.isComposing) void accounts.add();
    }}
  />
  <div>
    <Button busy={accounts.busy} onclick={() => accounts.add()}>Neues Konto</Button>
  </div>
{/if}

<style>
  .soft {
    color: var(--soft);
  }

  .account {
    display: grid;
    gap: var(--space-4);
  }
</style>
