import { setFlagsFromString } from 'node:v8';
import { runInNewContext } from 'node:vm';
import { MeshBasicMaterial } from 'three';
import { describe, expect, it } from 'vitest';
import { buildBody } from '../src/office/figure/body/body';
import { FigureMesh } from '../src/office/figure/figureMesh';
import { standardLook } from '../src/office/figure/look';
import { poseSize } from '../src/office/figure/pose';
import { poses } from '../src/office/figure/poses';
import { figureAt } from './support/officeCamera';

setFlagsFromString('--expose-gc');
const collect = runInNewContext('gc') as () => void;

function bytesEach(times: number, work: () => void): number {
  for (let turn = 0; turn < times * 3; turn += 1) work();
  collect();
  const before = process.memoryUsage().heapUsed;
  for (let turn = 0; turn < times; turn += 1) work();
  return (process.memoryUsage().heapUsed - before) / times;
}

describe('place', () => {
  it('placing_a_figure_allocates_nothing', () => {
    const body = buildBody(standardLook('a', 'cto'), '0');
    const figure = new FigureMesh({ body }, new MeshBasicMaterial());
    const pose = new Float32Array(poseSize);
    poses.dance(pose, 1.3, 1);
    const standing = figureAt('9', 1, 2, { yaw: 1, pose });
    expect(bytesEach(20_000, () => figure.place(standing))).toBeLessThan(16);
  });
});
