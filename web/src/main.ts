import { mount } from 'svelte';
import App from './App.svelte';
import { live } from './api/live.svelte';
import { reloadOnNewLink, sourceFor } from './connect';

const target = document.getElementById('app')!;

if (import.meta.env.MODE === 'gallery') {
  const { default: Gallery } = await import('./gallery/Gallery.svelte');
  mount(Gallery, { target });
} else {
  reloadOnNewLink();
  mount(App, { target });
  sourceFor(import.meta.env.MODE)
    .then((source) => (source ? live.start(source) : live.close()))
    .catch((error) => {
      live.close();
      reportError(error);
    });
}
