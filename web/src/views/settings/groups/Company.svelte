<script lang="ts">
  import Field from '../../../parts/Field.svelte';
  import { problemAt } from '../problems';
  import { settings } from '../store.svelte';
  import GroupSave from './GroupSave.svelte';
  import Section from './Section.svelte';

  const group = settings.company;
</script>

{#if settings.view && !settings.view.company}
  <p class="gone">Das Budget steht in der Datenbank, sie antwortet gerade nicht.</p>
{:else}
  <Section title="Firma">
    <Field
      label="Budget je Thema in Dollar"
      inputmode="decimal"
      bind:value={group.form.budget}
      hint="So viel darf ein Thema kosten, bevor Floor Zero dich fragt."
      problem={problemAt(group.problems, 'company.topicBudgetUsd')}
    />
    <GroupSave {group} fields={['company.topicBudgetUsd']} />
  </Section>
{/if}

<style>
  .gone {
    padding: var(--space-24) 0;
    border-top: 1px solid var(--line);
    color: var(--soft);
  }
</style>
