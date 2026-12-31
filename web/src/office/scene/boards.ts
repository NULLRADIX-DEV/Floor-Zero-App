import { CanvasTexture, Mesh, PlaneGeometry } from 'three';
import { pieces, type PieceKind } from '../floor/pieces';
import { randomOf } from '../random';
import type { OfficePlan } from '../state';
import { drawnTexture, type Shared } from './shared';
import type { Brush } from './surfaces/brush';
import { drawNumberBoard, type BoardNumbers } from './surfaces/numberBoard';
import { pictureMaterial } from './surfaces/pictureMaterial';
import { drawPlanBoard } from './surfaces/planBoard';

interface Hanging {
  kind: PieceKind;
  pixels: readonly [width: number, height: number];
  size: readonly [width: number, height: number]; // metres
  y: number;
  proud: number; // metres in front of the frame's middle
  light: boolean;
}

const planFrame: Hanging = {
  kind: 'planBoard',
  pixels: [1440, 620],
  size: [4.2, 1.76],
  y: 1.71,
  proud: 0.031,
  light: true,
};
const numberFrame: Hanging = {
  kind: 'numberBoard',
  pixels: [1024, 300],
  size: [3.6, 1.05],
  y: 1.76,
  proud: 0.04,
  light: false,
};

// a drawn picture on its frame, painted again only for new values
class Board {
  readonly mesh: Mesh;
  readonly #texture: CanvasTexture<HTMLCanvasElement>;
  #shown = '';

  constructor(frame: Hanging, shared: Shared) {
    const [width, height] = frame.size;
    this.#texture = drawnTexture(...frame.pixels, () => {});
    const material = pictureMaterial(shared, {
      map: this.#texture,
      width,
      height,
      light: frame.light,
    });
    this.mesh = new Mesh(new PlaneGeometry(width, height), material);
    const place = pieces.find((piece) => piece.kind === frame.kind)!;
    this.mesh.position.set(place.x, frame.y, place.z + frame.proud);
    this.mesh.name = frame.kind;
  }

  show(values: unknown, draw: (brush: Brush, width: number, height: number) => void): void {
    const next = JSON.stringify(values);
    if (next === this.#shown) return;
    this.#shown = next;
    const canvas = this.#texture.image;
    draw(canvas.getContext('2d')!, canvas.width, canvas.height);
    this.#texture.needsUpdate = true;
  }

  dispose(): void {
    this.mesh.geometry.dispose();
    (this.mesh.material as { dispose(): void }).dispose();
    this.#texture.dispose();
  }
}

export class Boards {
  readonly #plan: Board;
  readonly #numbers: Board;
  readonly objects: readonly Mesh[];

  constructor(shared: Shared) {
    this.#plan = new Board(planFrame, shared);
    this.#numbers = new Board(numberFrame, shared);
    this.objects = [this.#plan.mesh, this.#numbers.mesh];
  }

  show(plan: OfficePlan | null, numbers: BoardNumbers): void {
    this.#plan.show(plan, (brush, width, height) =>
      drawPlanBoard(brush, width, height, plan, randomOf('planBoard')),
    );
    this.#numbers.show(numbers, (brush, width, height) =>
      drawNumberBoard(brush, width, height, numbers),
    );
  }

  dispose(): void {
    this.#plan.dispose();
    this.#numbers.dispose();
  }
}
