import { mount, unmount } from 'svelte';
import Layer from './Labels.svelte';
import type { Labels } from './labels.svelte.js';

export function showLabels(target: HTMLElement, labels: Labels) {
  const props = $state({ labels, dots: false });
  const component = mount(Layer, { target, props });
  return {
    dots(on: boolean): void {
      props.dots = on;
    },
    destroy: () => void unmount(component),
  };
}
