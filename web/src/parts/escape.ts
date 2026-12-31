import { on } from 'svelte/events';

// Escape in an open form closes the form, not what lies around it
export const escapeCloses = (close: () => void) => (form: HTMLElement) =>
  on(form, 'keydown', (event) => {
    if (event.key !== 'Escape' || event.defaultPrevented || event.isComposing) return;
    event.preventDefault();
    event.stopPropagation();
    close();
  });
