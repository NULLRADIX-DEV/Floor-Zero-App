// the text at the top edge stays where it is, however its entry wraps
export function holdPlace(scroller: HTMLElement): (() => number) | undefined {
  // offsetTop, an entry that is just appearing is drawn a little lower
  const entry = [...scroller.querySelectorAll<HTMLElement>('[data-entry]')].find(
    (one) => one.offsetTop + one.offsetHeight > scroller.scrollTop,
  );
  if (!entry) return undefined;
  const line = entry.offsetTop < scroller.scrollTop ? lineAt(entry, edgeOf(scroller)) : undefined;
  const top = () =>
    entry.offsetTop +
    (line?.startContainer.isConnected
      ? line.getBoundingClientRect().top - entry.getBoundingClientRect().top
      : 0);
  const gap = top() - scroller.scrollTop;
  // where to scroll to, nothing once the entry is gone
  return () => (entry.isConnected ? top() - gap : scroller.scrollTop);
}

const edgeOf = (scroller: HTMLElement) => scroller.getBoundingClientRect().top;

// the first character below the edge
function lineAt(entry: HTMLElement, edge: number): Range | undefined {
  const walker = document.createTreeWalker(entry, NodeFilter.SHOW_TEXT);
  const range = document.createRange();
  for (let node = walker.nextNode() as Text | null; node; node = walker.nextNode() as Text | null) {
    range.selectNodeContents(node);
    if (range.getBoundingClientRect().bottom <= edge) continue;
    let [from, to] = [0, node.length - 1];
    while (from < to) {
      const middle = (from + to) >> 1;
      range.setStart(node, middle);
      range.setEnd(node, middle + 1);
      if (range.getBoundingClientRect().top < edge) from = middle + 1;
      else to = middle;
    }
    range.setStart(node, from);
    range.setEnd(node, Math.min(from + 1, node.length));
    return range;
  }
  return undefined;
}
