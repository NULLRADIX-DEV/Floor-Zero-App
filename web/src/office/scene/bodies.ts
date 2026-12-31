import { Group, type Material } from 'three';
import { FigureMesh } from '../figure/figureMesh';
import { FigureShadows } from '../figure/figureShadow';
import type { Figure } from '../sim/shapes';
import type { Stage } from './stage';
import type { Workshop } from './workshopClient';

interface Member {
  look: string;
  mesh: FigureMesh | null;
}

const firstRoom = 48; // figures the shadows are made for

// one body per figure, a new look swaps it when the new one is there
export class Bodies {
  readonly object = new Group();
  readonly #members = new Map<string, Member>();
  readonly #coming = new Set<Promise<void>>();
  #shadows = new FigureShadows(firstRoom);
  #room = firstRoom;
  #warmed = false;

  constructor(
    private readonly workshop: Workshop,
    private readonly material: Material,
    private readonly depth: Material,
    private readonly stage: Stage,
    private readonly built: () => Promise<void>,
    private readonly unseen: () => boolean, // nothing was drawn yet
  ) {
    this.object.add(this.#shadows.object);
  }

  get(id: string): FigureMesh | null {
    return this.#members.get(id)?.mesh ?? null;
  }

  want(figures: readonly Figure[]): void {
    const present = new Set(figures.map(({ id }) => id));
    for (const [id, member] of this.#members)
      if (!present.has(id)) {
        member.mesh?.dispose();
        this.#members.delete(id);
      }
    for (const figure of figures) {
      const look = JSON.stringify(figure.look);
      const member = this.#members.get(figure.id);
      if (member?.look === look) continue;
      const wanted: Member = { look, mesh: member?.mesh ?? null };
      this.#members.set(figure.id, wanted);
      this.#fetch(figure, wanted);
    }
    this.#grow(figures.length);
  }

  async arrived(): Promise<void> {
    while (this.#coming.size) await Promise.all(this.#coming);
  }

  place(figures: readonly Figure[]): void {
    const shown: Figure[] = [];
    for (const figure of figures) {
      const mesh = this.get(figure.id);
      if (!mesh) continue;
      mesh.place(figure);
      shown.push(figure);
    }
    this.#shadows.place(shown);
  }

  clear(): void {
    for (const { mesh } of this.#members.values()) mesh?.dispose();
    this.#members.clear();
    this.#warmed = false;
    this.#shadows.dispose();
    this.#shadows = new FigureShadows(this.#room);
    this.object.add(this.#shadows.object);
  }

  dispose(): void {
    this.clear();
    this.#shadows.dispose();
  }

  #grow(count: number): void {
    if (count <= this.#room) return;
    this.#room = count * 2;
    this.#shadows.dispose();
    this.#shadows = new FigureShadows(this.#room);
    this.object.add(this.#shadows.object);
  }

  #fetch(figure: Figure, member: Member): void {
    const coming: Promise<void> = this.#make(figure, member)
      // somebody without a body is missing, the office goes on
      .catch((error: unknown) => {
        if (this.#members.get(figure.id) === member) console.warn(error);
      })
      .finally(() => this.#coming.delete(coming));
    this.#coming.add(coming);
  }

  async #make(figure: Figure, member: Member): Promise<void> {
    const parts = await this.workshop.figure(figure.look, figure.id);
    await this.built();
    if (this.#members.get(figure.id) !== member) return;
    let made: FigureMesh | null = null;
    // the first body compiles the shadow shader of all, but only while nobody sees the warm draw
    const warm = !this.#warmed && this.unseen();
    this.#warmed = true;
    const brought = await this.stage.bring(
      () => {
        made = new FigureMesh(parts, this.material);
        made.object.traverse((one) => (one.customDepthMaterial = this.depth));
        made.place(figure);
        return [made.object];
      },
      this.object,
      warm,
    );
    const mesh = made as FigureMesh | null;
    if (!brought || this.#members.get(figure.id) !== member) return mesh?.dispose();
    member.mesh?.dispose();
    member.mesh = mesh;
  }
}
