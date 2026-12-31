import type { Object3D, Points, ShaderMaterial, SkinnedMesh } from 'three';
import { pace } from '../../../motion/pace';
import { pull, settle, type Spring } from '../../../motion/spring';
import type { FigureMesh } from '../../figure/figureMesh';
import type { Workshop } from '../../scene/workshopClient';
import { DotPoints } from './points';
import type { createDotShaders, Person } from './shaders';

const hoverGain = 1.35;

const spring = (value: number): Spring => ({ value, speed: 0 });

function toward(one: Spring, goal: number, seconds: number, jump: boolean): number {
  if (jump) settle(one, goal);
  else pull(one, goal, pace.dimRate, seconds);
  return one.value;
}

function skinOf(figure: FigureMesh): SkinnedMesh {
  return figure.object.children.find((one) => (one as SkinnedMesh).isSkinnedMesh) as SkinnedMesh;
}

// the points of one body, they follow its bones
export class DottedPerson {
  readonly ready: Promise<void>;
  readonly #uniforms: Person = {
    bones: { value: null },
    level: { value: 1 },
    glow: { value: 0 },
    there: { value: 0 },
  };
  readonly #material: ShaderMaterial;
  #points: DotPoints | null = null;
  #zoom = 0;
  #visible = false;
  #gone = false;
  readonly #hover = spring(1);
  readonly #news = spring(0);
  readonly #there = spring(0);

  constructor(
    id: string,
    readonly figure: FigureMesh,
    shaders: ReturnType<typeof createDotShaders>,
    workshop: Workshop,
    add = async (points: Object3D, body: Object3D): Promise<unknown> => body.add(points),
  ) {
    const { skeleton } = skinOf(figure);
    if (!skeleton.boneTexture) skeleton.computeBoneTexture();
    this.#uniforms.bones.value = skeleton.boneTexture;
    this.#material = shaders.body(this.#uniforms);
    this.ready = workshop
      .figureDots(id)
      .then(async (cloud) => {
        if (this.#gone) return;
        this.#points = new DotPoints(cloud, this.#material);
        this.#points.zoom(this.#zoom);
        this.#points.object.visible = this.#visible;
        await add(this.#points.object, this.figure.object);
        if (this.#gone) this.#points.dispose();
      })
      // somebody without points stays a dark body
      .catch((error: unknown) => console.warn(error));
  }

  get points(): Points | null {
    return this.#points?.object ?? null;
  }

  // a message: rises softly to about 1 and goes again
  burst(): void {
    this.#news.speed = Math.E * pace.dimRate * (1 - this.#news.value);
  }

  // drawn says whether the points can be seen, only then they fade in
  step(awake: number, hovered: boolean, seconds: number, motion: boolean, drawn = true): void {
    const jump = !motion || seconds === 0;
    this.#uniforms.level.value =
      awake * toward(this.#hover, hovered ? hoverGain : 1, seconds, jump);
    this.#uniforms.glow.value = toward(this.#news, 0, seconds, !motion);
    if (this.#points && drawn) this.#uniforms.there.value = toward(this.#there, 1, seconds, jump);
  }

  show(visible: boolean): void {
    this.#visible = visible;
    if (this.#points) this.#points.object.visible = visible;
  }

  zoom(zoom: number): void {
    this.#zoom = zoom;
    this.#points?.zoom(zoom);
  }

  dispose(): void {
    this.#gone = true;
    this.#points?.dispose();
    this.#material.dispose();
  }
}
