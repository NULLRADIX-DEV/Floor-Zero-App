import {
  AmbientLight,
  Matrix4,
  OrthographicCamera,
  PerspectiveCamera,
  Scene,
  SkinnedMesh,
  Vector3,
  WebGLRenderer,
} from 'three';
import { afterEach, describe, expect, it } from 'vitest';
import { buildBody } from '../src/office/figure/body/body';
import { FigureMesh } from '../src/office/figure/figureMesh';
import { FigureShadows } from '../src/office/figure/figureShadow';
import { standardLook } from '../src/office/figure/look';
import { poseSize } from '../src/office/figure/pose';
import { poses } from '../src/office/figure/poses';
import { bones, scaleOf } from '../src/office/figure/skeleton';
import { createMaterials } from '../src/office/scene/materials';
import { createShared } from '../src/office/scene/shared';
import type { Figure } from '../src/office/sim/shapes';
import { posed } from './support/figurePoints';
import { figureAt } from './support/officeCamera';

let renderer: WebGLRenderer | null = null;
afterEach(() => {
  renderer?.dispose();
  renderer?.forceContextLoss();
  renderer = null;
});

function stage() {
  renderer = new WebGLRenderer();
  renderer.setSize(640, 360);
  const failed: string[] = [];
  renderer.debug.onShaderError = (gl, program) =>
    void failed.push(gl.getProgramInfoLog(program) ?? '');
  const camera = new PerspectiveCamera(26, 640 / 360, 0.1, 100);
  camera.position.set(0, 1.2, 5);
  camera.lookAt(0, 0.9, 0);
  const scene = new Scene();
  scene.add(new AmbientLight());
  const material = createMaterials(createShared()).person;
  return { renderer, camera, scene, material, failed };
}

const standing = (over: Partial<Figure> = {}, pose: keyof typeof poses = 'stand'): Figure => {
  const out = new Float32Array(poseSize);
  poses[pose](out, 10, 1);
  return figureAt('9', 0, 0, { pose: out, ...over });
};

const parts = (role = 'allrounder') => ({
  body: buildBody(standardLook('a', role), '9'),
});

// highest point of everything that follows the bone, in the world
function top(figure: FigureMesh, name: string): number {
  figure.object.updateMatrixWorld(true);
  const mesh = figure.object.getObjectByProperty('isSkinnedMesh', true) as SkinnedMesh;
  const index = mesh.geometry.getAttribute('skinIndex');
  const bone = bones.findIndex((one) => one.name === name);
  const point = new Vector3();
  let highest = -Infinity;
  for (let vertex = 0; vertex < index.count; vertex += 1) {
    if (index.getX(vertex) !== bone) continue;
    mesh.getVertexPosition(vertex, point).applyMatrix4(mesh.matrixWorld);
    highest = Math.max(highest, point.y);
  }
  return highest;
}

const skinned = (figure: FigureMesh) =>
  figure.object.getObjectByProperty('isSkinnedMesh', true) as SkinnedMesh;

describe('figure', () => {
  it('hand_stands_where_the_bones_put_it', () => {
    const { material } = stage();
    const figure = new FigureMesh(parts(), material);
    const id = 'somebody';
    expect(Math.abs(scaleOf(id) - 1)).toBeGreaterThan(0.005);
    const out = new Float32Array(poseSize);
    poses.dance(out, 1.3, 1);
    figure.place(figureAt(id, 2, -1, { y: 0.4, yaw: 1.1, pose: out }));
    figure.object.updateMatrixWorld(true);
    const mesh = skinned(figure);
    const index = mesh.geometry.getAttribute('skinIndex');
    const local = new Vector3();
    const point = posed(out);
    const root = new Matrix4().makeRotationY(1.1).setPosition(2, 0.4, -1);
    root.scale(new Vector3().setScalar(scaleOf(id)));
    const position = mesh.geometry.getAttribute('position');
    for (let vertex = 0; vertex < index.count; vertex += 97) {
      local.fromBufferAttribute(position, vertex);
      const { x, y, z } = local;
      const wanted = point(bones[index.getX(vertex)]!.name, x, y, z).applyMatrix4(root);
      const found = mesh.getVertexPosition(vertex, local).applyMatrix4(mesh.matrixWorld);
      expect(found.distanceTo(wanted)).toBeLessThan(1e-4);
    }
    figure.dispose();
  });

  it('every_pose_stays_inside_its_sphere', () => {
    const { material } = stage();
    const point = new Vector3();
    for (const role of ['allrounder', 'frontend', 'devops']) {
      const figure = new FigureMesh(parts(role), material);
      const mesh = skinned(figure);
      const { center, radius } = mesh.boundingSphere!;
      const count = mesh.geometry.getAttribute('position').count;
      for (const pose of Object.values(poses))
        for (let moment = 0; moment < 20; moment += 1) {
          const out = new Float32Array(poseSize);
          pose(out, moment * 0.37, 2);
          figure.place(figureAt('9', 0, 0, { pose: out }));
          figure.object.updateMatrixWorld(true);
          let farthest = 0;
          for (let vertex = 0; vertex < count; vertex += 7)
            farthest = Math.max(farthest, mesh.getVertexPosition(vertex, point).distanceTo(center));
          expect(farthest).toBeLessThanOrEqual(radius);
        }
      figure.dispose();
    }
  });

  it('raised_hand_alone_in_the_picture_is_drawn', () => {
    const { renderer, scene, material } = stage();
    const figure = new FigureMesh(parts(), material);
    scene.add(figure.object);
    figure.place(standing({}, 'hand'));
    const fingers = top(figure, 'foreRight');
    expect(top(figure, 'head')).toBeLessThan(fingers - 0.1);
    const camera = new OrthographicCamera(-2, 2, fingers + 0.3, fingers - 0.08, 0.1, 20);
    camera.position.set(0, 0, 5);
    renderer.render(scene, camera);
    expect(renderer.info.render.triangles).toBeGreaterThan(5000);
    figure.dispose();
  });

  it('every_figure_shares_one_material_and_throws_a_shadow', () => {
    const { material } = stage();
    for (const role of ['cto', 'tester']) {
      const mesh = skinned(new FigureMesh(parts(role), material));
      expect(mesh.material).toBe(material);
      expect([mesh.castShadow, mesh.receiveShadow]).toEqual([true, true]);
    }
  });

  it('shadow_spots_follow_the_figures', () => {
    const { renderer, camera, scene } = stage();
    const shadows = new FigureShadows(2);
    scene.add(shadows.object);
    shadows.place([figureAt('1', 0, 0)]);
    renderer.render(scene, camera);
    const sent = shadows.object.instanceMatrix.version;
    shadows.place([figureAt('1', 100, 0), figureAt('2', 101, 0), figureAt('3', 102, 0)]);
    expect(shadows.object.count).toBe(2);
    expect(shadows.object.instanceMatrix.version).toBeGreaterThan(sent);
    camera.position.set(100, 1.2, 5);
    renderer.render(scene, camera);
    expect(renderer.info.render.triangles).toBe(40);
    shadows.dispose();
  });

  it('mesh_follows_the_pose', () => {
    const { material } = stage();
    const figure = new FigureMesh(parts(), material);
    figure.place(standing({}, 'stand'));
    expect(top(figure, 'foreRight')).toBeLessThan(top(figure, 'head'));
    figure.place(standing({}, 'hand'));
    expect(top(figure, 'foreRight')).toBeGreaterThan(top(figure, 'head'));
    figure.place(standing({ x: 3, z: -2, yaw: Math.PI / 2 }));
    expect(figure.object.position.toArray()).toEqual([3, 0, -2]);
    expect(figure.object.rotation.y).toBe(Math.PI / 2);
    expect(figure.bones.length).toBe(bones.length);
    figure.dispose();
  });

  it('changed_look_frees_the_old_body', () => {
    const { renderer, camera, scene, material, failed } = stage();
    const first = new FigureMesh(parts('cto'), material);
    scene.add(first.object);
    first.place(standing());
    renderer.render(scene, camera);
    expect(renderer.info.render.triangles).toBeGreaterThan(5000);
    const one = { ...renderer.info.memory };
    first.dispose();
    const second = new FigureMesh(parts('tester'), material);
    scene.add(second.object);
    second.place(standing());
    renderer.render(scene, camera);
    expect(renderer.info.memory.geometries).toBe(one.geometries);
    expect(renderer.info.memory.textures).toBe(one.textures);
    second.dispose();
    renderer.render(scene, camera);
    expect(renderer.info.memory.geometries).toBe(one.geometries - 1);
    expect(renderer.info.memory.textures).toBe(one.textures - 1);
    expect(scene.children.length).toBe(1);
    expect(failed).toEqual([]);
  });

  it('figure_outside_the_picture_is_not_drawn', () => {
    const { renderer, camera, scene, material } = stage();
    const figure = new FigureMesh(parts(), material);
    scene.add(figure.object);
    figure.place(standing());
    renderer.render(scene, camera);
    expect(renderer.info.render.triangles).toBeGreaterThan(5000);
    figure.place(standing({ x: 100 }));
    renderer.render(scene, camera);
    expect(renderer.info.render.triangles).toBe(0);
    figure.place(standing({ x: 0 }, 'hand'));
    renderer.render(scene, camera);
    expect(renderer.info.render.triangles).toBeGreaterThan(5000);
    figure.dispose();
  });

  it('shadow_spot_lies_under_every_figure', () => {
    const { renderer, camera, scene } = stage();
    const shadows = new FigureShadows(30);
    scene.add(shadows.object);
    shadows.place([figureAt('1', 0, 0), figureAt('2', 1, -1)]);
    renderer.render(scene, camera);
    expect(shadows.object.count).toBe(2);
    expect(renderer.info.render.triangles).toBe(40);
    const spot = new Matrix4();
    shadows.object.getMatrixAt(1, spot);
    const place = new Vector3().setFromMatrixPosition(spot);
    expect([place.x, place.z]).toEqual([1, -1]);
    expect(place.y).toBeGreaterThan(0.005);
    shadows.dispose();
  });
});
