// the elements of the office in its host: the canvas and above it the names
export class Surface {
  readonly root = document.createElement('div');
  readonly canvas = document.createElement('canvas');
  readonly names = document.createElement('div');
  private readonly sizes: ResizeObserver;

  constructor(host: HTMLElement, resized: () => void) {
    Object.assign(this.root.style, {
      position: 'relative',
      width: '100%',
      height: '100%',
      overflow: 'hidden',
    });
    Object.assign(this.canvas.style, {
      position: 'absolute',
      inset: '0',
      width: '100%',
      height: '100%',
      display: 'block',
    });
    Object.assign(this.names.style, {
      position: 'absolute',
      inset: '0',
      pointerEvents: 'none',
      touchAction: 'none',
    });
    this.root.append(this.canvas, this.names);
    host.append(this.root);
    this.sizes = new ResizeObserver(resized);
    this.sizes.observe(this.root);
  }

  get size(): { width: number; height: number } {
    return { width: this.root.clientWidth, height: this.root.clientHeight };
  }

  destroy(): void {
    this.sizes.disconnect();
    this.root.remove();
  }
}

export function canDraw(): boolean {
  const context = document.createElement('canvas').getContext('webgl2');
  context?.getExtension('WEBGL_lose_context')?.loseContext();
  return context !== null;
}
