import { onDestroy, untrack } from 'svelte';
import { CallProblem } from '../api/call';
import { live } from '../api/live.svelte';
import { Refused, succeeded, tellLate, whileShown, type Lost } from './late';

const reason = (error: unknown) => (error as Error).message;

// a call that got no answer may still have arrived
export const isUnanswered = (error: unknown) =>
  error instanceof CallProblem && error.code === 'offline';

// The newest answer wins, a failed reload keeps what is shown
export function loaded<T>(load: () => Promise<T>) {
  let value = $state.raw<T>();
  let problem = $state<string>();
  let turn = 0;

  async function read(): Promise<void> {
    const mine = ++turn;
    problem = undefined;
    try {
      const next = await load();
      if (mine === turn) value = next;
    } catch (error) {
      if (mine === turn) problem = reason(error);
    }
  }

  return {
    get value() {
      return value;
    },
    set value(next) {
      value = next;
    },
    get problem() {
      return problem;
    },
    read,
  };
}

// read when the view opens and again after every fresh start of the host
export function loadedOnStart<T>(load: () => Promise<T>) {
  const answer = loaded(load);
  $effect(() => {
    void live.fresh;
    untrack(() => void answer.read());
  });
  return answer;
}

// with lost, a failure nobody is there to see is told in the strip
export function action(lost?: () => Lost, shown = lost && whileShown()) {
  let busy = $state(false);
  let problem = $state<string>();

  async function run(
    work: () => Promise<unknown>,
    say = reason,
    about = lost?.(),
  ): Promise<boolean> {
    if (busy) return false;
    busy = true;
    problem = undefined;
    try {
      await work();
      if (about) succeeded(about.key);
      return true;
    } catch (error) {
      if (!(error instanceof Refused)) problem = say(error);
      if (about && shown && !shown()) tellLate(about, error);
      return false;
    } finally {
      busy = false;
    }
  }

  return {
    get busy() {
      return busy;
    },
    get problem() {
      return problem;
    },
    clear: () => (problem = undefined),
    run,
  };
}

const kept = new Map<string, unknown>();

// what outlives its component, one per key
export function keptFor<T>(key: string, make: () => T): T {
  if (!kept.has(key)) kept.set(key, make());
  return kept.get(key) as T;
}

export const dropKept = (key: string) => void kept.delete(key);

export const forgetSent = () => kept.clear();

function sending<T>(id: string) {
  const viewers = new Set<() => boolean>();
  // an answer counts until the host starts afresh and says how things are
  let answered = $state.raw<{ value: T; fresh: number }>();
  let tried = $state.raw<T>();
  const call = action(undefined, () => [...viewers].some((shown) => shown()));
  const sent = () => (answered?.fresh === live.fresh ? answered.value : undefined);

  return {
    get busy() {
      return call.busy;
    },
    get problem() {
      return call.problem;
    },
    get sent() {
      return sent();
    },
    // what a failed call tried to send
    get tried() {
      return call.problem ? tried : undefined;
    },
    send: (value: T, about: Lost, work: () => Promise<unknown>, say?: (error: unknown) => string) =>
      call.run(
        async () => {
          tried = value;
          await work();
          answered = { value, fresh: live.fresh };
        },
        say,
        about,
      ),
    join() {
      const shown = whileShown();
      viewers.add(shown);
      onDestroy(() => {
        viewers.delete(shown);
        if (!viewers.size && !call.busy && !call.problem && sent() === undefined) dropKept(id);
      });
    },
  };
}

// call while a component starts: what was sent for this id outlives it
export function keptSending<T>(id: string): ReturnType<typeof sending<T>> {
  const known = keptFor(id, () => sending<T>(id));
  known.join();
  return known;
}
