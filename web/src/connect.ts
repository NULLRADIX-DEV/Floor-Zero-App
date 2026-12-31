import { enter } from './api/enter';
import { hostSource, type LiveSource } from './api/source';

// null: this window has no way in
export async function sourceFor(mode: string): Promise<LiveSource | null> {
  // DEV is false in a build, so the sample company is not part of it
  if (import.meta.env.DEV && mode === 'sample')
    return (await import('./sample/sampleSource')).sampleSource();
  return (await enter()) ? hostSource() : null;
}

// a new link in the same tab changes only the ticket, which loads nothing
export function reloadOnNewLink(): void {
  addEventListener('hashchange', () => location.reload());
}
