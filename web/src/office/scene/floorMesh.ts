import { Mesh, MeshStandardMaterial, PlaneGeometry } from 'three';
import { floorSize } from '../floor/rooms';
import { randomOf } from '../random';
import { lit } from './materials';
import { drawnTexture, type Shared } from './shared';
import { drawFloor, pixelsPerMetre } from './surfaces/floor';

export function floorMesh(shared: Shared): Mesh<PlaneGeometry, MeshStandardMaterial> {
  const width = floorSize.width * pixelsPerMetre;
  const height = floorSize.depth * pixelsPerMetre;
  const map = drawnTexture(width, height, (brush) =>
    drawFloor(brush, width, height, randomOf('floor')),
  );
  const material = lit(new MeshStandardMaterial({ map, roughness: 0.55, metalness: 0.05 }), shared);
  const mesh = new Mesh(new PlaneGeometry(floorSize.width, floorSize.depth), material);
  mesh.name = 'floor';
  mesh.rotation.x = -Math.PI / 2;
  mesh.position.set(floorSize.width / 2, 0, floorSize.depth / 2);
  mesh.receiveShadow = true;
  return mesh;
}
