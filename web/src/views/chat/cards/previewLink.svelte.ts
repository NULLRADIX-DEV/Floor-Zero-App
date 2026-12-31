import { live } from '../../../api/live.svelte';
import { action } from '../../../parts/calls.svelte';
import { failed, notLoaded } from '../../../parts/failures';

// A link lasts an hour, so every look asks for its own
export function previewLink(previewId: () => string) {
  const opening = action();
  let url = $state<string | null>(null);
  let broken = $state(false);

  return {
    get url() {
      return broken ? null : url;
    },
    get problem() {
      return broken ? notLoaded : opening.problem;
    },
    open: () =>
      opening.run(async () => {
        url = null;
        broken = false;
        url = (await live.call('previews.open', { previewId: previewId() })).url;
      }, failed(notLoaded)),
    broke: () => (broken = true),
    drop: () => {
      url = null;
      broken = false;
    },
  };
}
