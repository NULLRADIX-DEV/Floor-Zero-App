import { layout } from '../../frame/layout.svelte';

// less than this holds neither the menu nor the radio lines
const least = 260;

// the margin of the window on both sides
const sides = () => (layout.width < 480 ? 32 : 48);

// what sheet and chat leave of the window
export const freeWidth = (): number =>
  layout.width - layout.cover.left - layout.dockSpace - sides();

export const noRoom = (): boolean => layout.coversFoot || freeWidth() < least;
