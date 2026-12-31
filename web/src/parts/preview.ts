import type { PreviewView } from '../api/types.gen';

// what a browser can show, the rest only has a name and a size
export const isShown = ({ kind }: PreviewView): boolean =>
  ['picture', 'video', 'page'].includes(kind);
