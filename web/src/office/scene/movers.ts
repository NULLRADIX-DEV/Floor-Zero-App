import { Group, type Material, type Mesh, type Object3D } from 'three';
import type { Frame } from '../views/view';
import { Chairs } from './chairs';
import { createBag } from './effects/bag';
import { createBall } from './effects/ball';
import type { Effect } from './effects/effect';
import type { Materials } from './materials';
import { listed, partObjects } from './partObjects';
import type { MovablePart } from './workshop';

function bagGroup(piece: MovablePart, materials: Materials, depth: Material): Group {
  const group = new Group();
  group.add(...listed(partObjects(piece.part, materials, depth)));
  group.position.set(piece.x, piece.y, piece.z);
  group.rotation.y = piece.yaw;
  group.name = `${piece.kind}:${piece.id}`;
  return group;
}

// what stands on its own and can be moved
export class Movers {
  readonly objects: readonly Object3D[];
  readonly #chairs: Chairs;
  readonly #bags: readonly Group[];
  readonly #effects: Effect[];

  constructor(pieces: readonly MovablePart[], materials: Materials, depth: Material) {
    const chairs = pieces.filter((piece) => piece.kind === 'chair');
    this.#chairs = new Chairs(chairs, materials, depth);
    this.#bags = pieces
      .filter((piece) => piece.kind === 'bag')
      .map((piece) => bagGroup(piece, materials, depth));
    const ball = createBall();
    this.#effects = [...this.#bags.map(createBag), ball];
    this.objects = [this.#chairs.object, ...this.#chairs.anchors, ...this.#bags, ball.object];
  }

  step(frame: Frame): void {
    this.#chairs.follow(frame.company.chairs);
    for (const effect of this.#effects) effect.step(frame);
  }

  destroy(): void {
    for (const effect of this.#effects) effect.destroy();
    this.#chairs.dispose();
    for (const bag of this.#bags) bag.traverse((one) => (one as Partial<Mesh>).geometry?.dispose());
  }
}
