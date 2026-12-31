import { live } from '../api/live.svelte';
import { announce } from './announce.svelte';

function current(): [string, string][] {
  const people = live.section('people');
  const questions = [...live.section('questions').values()]
    .filter((question) => question.state === 'open')
    .map((question): [string, string] => {
      const name = people.get(question.personId ?? '')?.name;
      return [question.id, name ? `Neue Frage von ${name}.` : 'Neue Frage.'];
    });
  const orders = [...live.section('orders').values()]
    .filter((order) => order.state === 'done')
    .map((order): [string, string] => [order.id, `Fertig: ${order.title}`]);
  return [...questions, ...orders];
}

// says what is new, not what was there at a start
export function announceNews(): void {
  let known = new Set<string>();
  let start = 0;

  $effect(() => {
    const now = current();
    // one text for the whole step, or only the last one would be heard
    const news = now.filter(([id]) => !known.has(id)).map(([, text]) => text);
    if (live.fresh === start && start && news.length) announce(news.join(' '));
    start = live.fresh;
    known = new Set(now.map(([id]) => id));
  });
}
