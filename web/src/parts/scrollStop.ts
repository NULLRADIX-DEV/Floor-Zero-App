// Text that scrolls has to be reachable with the keyboard
export function scrollStop(node: HTMLElement): () => void {
  const observer = new ResizeObserver(() => {
    const scrolls = node.scrollWidth > node.clientWidth || node.scrollHeight > node.clientHeight;
    if (scrolls) node.tabIndex = 0;
    else node.removeAttribute('tabindex');
  });
  observer.observe(node);
  return () => observer.disconnect();
}
