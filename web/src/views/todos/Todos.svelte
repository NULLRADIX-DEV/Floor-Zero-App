<script lang="ts">
  import { SvelteMap, SvelteSet } from 'svelte/reactivity';
  import { live } from '../../api/live.svelte';
  import type { AppCalls } from '../../api/types.gen';
  import { layout } from '../../frame/layout.svelte';
  import Ask from '../../parts/Ask.svelte';
  import { failed, failures } from '../../parts/failures';
  import GroupTitle from '../../parts/GroupTitle.svelte';
  import { succeeded, tellLate, whileShown } from '../../parts/late';
  import List from '../../parts/List.svelte';
  import Nothing from '../../parts/Nothing.svelte';
  import { cancelling } from './cancelling.svelte';
  import TodoRow from './TodoRow.svelte';
  import { sortTodos, type Todo } from './todos';

  const ticked = new SvelteSet<string>();
  const problems = new SvelteMap<string, string>();
  let asking = $state(false);
  let toCancel = $state.raw<Todo | null>(null);
  const shown = whileShown();
  const undone = {
    'orders.check': 'nicht abgehakt',
    'orders.urgent': 'nicht als dringend vorgemerkt',
    'orders.cancel': 'nicht abgebrochen',
  };

  // what the host has since said counts again
  $effect(() => {
    for (const id of ticked)
      if (live.section('orders').get(id)?.state !== 'done') ticked.delete(id);
  });

  const todos = $derived(sortTodos(live, ticked));
  const lines = $derived(
    (
      [
        ['Braucht dich', todos.needsYou],
        ['In Arbeit', todos.running],
        ['Fertig', todos.done],
        ['Zuletzt abgehakt', todos.checked],
      ] as const
    ).flatMap(([heading, group]) =>
      group.length
        ? [{ key: heading, heading }, ...group.map((todo) => ({ key: todo.id, todo }))]
        : [],
    ),
  );

  const nameOf = (todo: Todo) =>
    live
      .section('people')
      .get(todo.personId ?? live.section('chats').get(todo.chatId ?? '')?.personId ?? '')?.name;

  // true when the host took it
  async function send(
    name: 'orders.check' | 'orders.urgent' | 'orders.cancel',
    request: AppCalls[typeof name]['request'],
  ): Promise<boolean> {
    problems.delete(request.orderId);
    const title = live.section('orders').get(request.orderId)?.title;
    const about = { key: `${name}:${request.orderId}`, what: `Auftrag „${title}“ ${undone[name]}` };
    try {
      await live.call(name, request);
      succeeded(about.key);
      return true;
    } catch (error) {
      const why = failed(name === 'orders.cancel' ? failures.cancel : failures.save)(error);
      if (shown()) problems.set(request.orderId, why);
      else tellLate(about, error);
      return false;
    }
  }

  async function tick(orderId: string): Promise<void> {
    ticked.add(orderId);
    if (!(await send('orders.check', { orderId }))) ticked.delete(orderId);
  }

  async function cancel(orderId: string): Promise<void> {
    if (cancelling.has(orderId)) return;
    cancelling.add(orderId);
    if (await send('orders.cancel', { orderId })) cancelling.answered(orderId);
    else cancelling.delete(orderId);
  }

  function open({ chatId }: Todo): void {
    // the id of a talk is the id of its person or of its topic
    if (chatId) layout.openChat({ kind: 'person', id: chatId });
  }

  function askToCancel(todo: Todo): void {
    toCancel = todo;
    asking = true;
  }
</script>

{#if lines.length}
  <List items={lines} key={({ key }) => key} label="To-dos">
    {#snippet row(line)}
      {#if 'heading' in line}
        <div class="heading"><GroupTitle title={line.heading} /></div>
      {:else}
        <TodoRow
          todo={line.todo}
          name={nameOf(line.todo)}
          problem={problems.get(line.todo.id)}
          isCancelling={cancelling.has(line.todo.id)}
          onopen={() => open(line.todo)}
          ontick={() => tick(line.todo.id)}
          onurgent={() => send('orders.urgent', { orderId: line.todo.id })}
          oncancel={() => askToCancel(line.todo)}
        />
      {/if}
    {/snippet}
  </List>
{:else}
  <Nothing text="Nichts offen. Schreib Helena, was als Nächstes ansteht." />
{/if}

<Ask
  bind:open={asking}
  title="Auftrag abbrechen?"
  text="„{toCancel?.title}“ wird nicht zu Ende gebracht."
  action="Auftrag abbrechen"
  cancel="Nein"
  onyes={() => cancel(toCancel!.id)}
/>

<style>
  .heading {
    padding: var(--space-24) 0 var(--space-8);
  }

  :global(li:first-child) .heading {
    padding-top: var(--space-4);
  }
</style>
