import { PerspectiveCamera, type Object3D, type Scene, type WebGLRenderer } from 'three';

// sees everything, only to upload what is new
function warmCamera(): PerspectiveCamera {
  const camera = new PerspectiveCamera(60, 1, 0.3, 400);
  camera.position.set(17, 70, 60);
  camera.lookAt(17, 0, 15);
  camera.updateMatrixWorld();
  return camera;
}

// one new thing per frame, its shaders are ready before it is drawn the first time
export class Stage {
  #queue: Promise<unknown> = Promise.resolve();
  #run = 0;
  #due: (() => void) | null = null;
  #handle = 0;
  #resting = false;
  readonly #camera = warmCamera();

  constructor(
    private readonly renderer: WebGLRenderer,
    private readonly scene: Scene,
  ) {}

  // false when cancelled, warm draws it into one pixel of the canvas
  bring(make: () => readonly Object3D[], parent: Object3D, warm: boolean): Promise<boolean> {
    const run = this.#run;
    const step = this.#queue.then(async () => {
      await this.#frame();
      if (run !== this.#run) return false;
      const objects = make();
      for (const object of objects) this.renderer.compile(object, this.#camera, this.scene);
      while (!this.#compiled()) {
        await this.#frame();
        if (run !== this.#run) return false;
      }
      for (const object of objects) parent.add(object);
      if (warm && objects.length) this.#upload(objects);
      return true;
    });
    this.#queue = step.catch(() => {});
    return step;
  }

  cancel(): void {
    this.#run += 1;
  }

  // no frame is asked for while the office rests
  rest(resting: boolean): void {
    this.#resting = resting;
    cancelAnimationFrame(this.#handle);
    this.#ask();
  }

  #frame(): Promise<void> {
    return new Promise((done) => {
      this.#due = done;
      this.#ask();
    });
  }

  #ask(): void {
    if (this.#resting || !this.#due) return;
    this.#handle = requestAnimationFrame(() => {
      const due = this.#due;
      this.#due = null;
      due?.();
    });
  }

  #compiled(): boolean {
    const programs = this.renderer.info.programs ?? [];
    return programs.every((program) => (program as unknown as { isReady(): boolean }).isReady());
  }

  #upload(objects: readonly Object3D[]): void {
    const culled: Object3D[] = [];
    for (const object of objects)
      object.traverse((one) => {
        if (one.frustumCulled) culled.push(one);
        one.frustumCulled = false;
      });
    this.renderer.setScissorTest(true);
    this.renderer.setScissor(0, 0, 1, 1);
    this.renderer.render(this.scene, this.#camera);
    this.renderer.setScissorTest(false);
    for (const one of culled) one.frustumCulled = true;
  }
}
