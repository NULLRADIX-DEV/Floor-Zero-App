import type { Attachment } from 'svelte/attachments';

const stops = 'a[href], button:enabled, input:enabled, textarea:enabled';
const ownsArrows = 'textarea, input:not([type="checkbox"])';

export function arrows(rows: string): Attachment<HTMLElement> {
  return (node) => {
    const stopsOf = (row: Element) =>
      row.matches(stops)
        ? [row]
        : [...row.querySelectorAll<HTMLElement>(stops)].filter(
            (stop) => !stop.closest('[popover]'),
          );

    function walk(event: KeyboardEvent): void {
      const from = event.target as HTMLElement;
      const all = [...node.querySelectorAll(rows)].filter((row) => stopsOf(row).length > 0);
      const current = all.findIndex((row) => row.contains(from));
      const next = { ArrowUp: current - 1, ArrowDown: current + 1, Home: 0, End: all.length - 1 };
      if (current < 0 || !(event.key in next) || from.matches(ownsArrows)) return;

      event.preventDefault();
      event.stopPropagation();
      const goal = all[next[event.key as keyof typeof next]];
      if (!goal) return;
      const column = stopsOf(all[current]!).indexOf(from);
      const goals = stopsOf(goal) as HTMLElement[];
      goals[Math.min(column, goals.length - 1)]!.focus();
    }

    node.addEventListener('keydown', walk);
    return () => node.removeEventListener('keydown', walk);
  };
}
