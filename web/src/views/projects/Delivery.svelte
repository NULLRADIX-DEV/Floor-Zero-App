<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import type { FieldProblem, ProjectDelivery } from '../../api/types.gen';
  import Button from '../../parts/Button.svelte';
  import { action } from '../../parts/calls.svelte';
  import { failed, failures } from '../../parts/failures';
  import Field from '../../parts/Field.svelte';
  import { Refused } from '../../parts/late';
  import Say from '../../parts/Say.svelte';
  import Switch from '../../parts/Switch.svelte';

  let { projectId, delivery }: { projectId: string; delivery: ProjectDelivery } = $props();

  const known = untrack(() => delivery);
  let workflow = $state(known.workflow ?? '');
  let environment = $state(known.environment ?? '');
  let afterEveryChange = $state(known.afterEveryChange);
  let problems = $state.raw<readonly FieldProblem[]>([]);
  let saved = $state(false);
  let changes = 0;
  const saving = action(() => ({
    key: `delivery:${projectId}`,
    what: `Ausliefern für ${live.section('projects').get(projectId)?.name} nicht gespeichert`,
  }));

  const hasWorkflow = $derived(workflow.trim() !== '');
  const problemAt = (field: string) => problems.find((problem) => problem.field === field)?.text;
  const elsewhere = $derived(
    problems.find(({ field }) => !['workflow', 'environment'].includes(field))?.text,
  );

  async function save(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    saved = false;
    problems = [];
    const sent = changes;
    await saving.run(async () => {
      const answer = await live.call('projects.save', {
        projectId,
        delivery: {
          workflow: workflow.trim() || null,
          environment: environment.trim() || null,
          afterEveryChange: hasWorkflow && afterEveryChange,
        },
      });
      problems = answer.problems;
      if (answer.problems.length) throw new Refused(answer.problems[0]!.text);
      saved = changes === sent;
    }, failed(failures.save));
  }

  function changed(): void {
    changes++;
    saved = false;
  }
</script>

<form onsubmit={save} oninput={changed}>
  <Field
    label="Name des Ablaufs"
    autocomplete="off"
    spellcheck={false}
    bind:value={workflow}
    problem={problemAt('workflow')}
  />
  <Field
    label="Umgebung"
    autocomplete="off"
    spellcheck={false}
    bind:value={environment}
    problem={problemAt('environment')}
  />
  <Switch
    label="Nach jeder Übernahme von selbst ausliefern"
    disabled={!hasWorkflow}
    hint={hasWorkflow ? undefined : 'Dafür braucht das Projekt einen Ablauf.'}
    bind:checked={() => hasWorkflow && afterEveryChange, (value) => (afterEveryChange = value)}
  />
  <p>
    <Button type="submit" busy={saving.busy}>Speichern</Button>
    <span role="status">{saved ? 'Gespeichert.' : ''}</span>
  </p>
  {#if saving.problem || elsewhere}
    <Say kind="trouble" text={(saving.problem ?? elsewhere)!} />
  {/if}
</form>

<style>
  form {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
  }

  p {
    display: flex;
    align-items: center;
    gap: var(--space-12);
    color: var(--soft);
    font-size: var(--text-13);
  }
</style>
