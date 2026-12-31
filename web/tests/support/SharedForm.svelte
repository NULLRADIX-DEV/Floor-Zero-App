<script lang="ts">
  import Button from '../../src/parts/Button.svelte';
  import { keptSending } from '../../src/parts/calls.svelte';
  import { escapeCloses } from '../../src/parts/escape';
  import Field from '../../src/parts/Field.svelte';
  import { failed, failures } from '../../src/parts/failures';
  import { handOver } from '../../src/parts/focus';
  import FormButtons from '../../src/parts/FormButtons.svelte';

  let { problem, onsave }: { problem?: string; onsave?: () => void } = $props();

  let open = $state(false);
  let done = $state(false);
  let name = $state('');
  const opener = handOver();
  const answer = handOver();
  const sending = keptSending<boolean>('shared');
  const about = { key: 'shared', what: 'Plan' };
  const fail = () => Promise.reject(new Error('boom'));

  const close = () => {
    opener.expect();
    open = false;
  };
</script>

{#if open}
  <form {@attach escapeCloses(close)} onsubmit={(event) => event.preventDefault()}>
    <Field label="Name" bind:value={name} />
    <FormButtons action="Speichern" onaction={onsave} oncancel={close} {problem} />
  </form>
{:else}
  <Button onclick={() => (open = true)} {@attach opener.take}>Ändern</Button>
{/if}

<Button onclick={() => sending.send(true, about, fail, failed(failures.approve))}>Senden</Button>
{#if sending.problem}<output>{sending.problem}</output>{/if}

{#if done}
  <p tabindex="-1" {@attach answer.take}>Freigegeben.</p>
{:else}
  <Button
    onclick={() => {
      answer.expect();
      done = true;
    }}
  >
    Freigeben
  </Button>
{/if}
