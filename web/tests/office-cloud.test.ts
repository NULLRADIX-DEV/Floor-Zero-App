import { BoxGeometry, BufferAttribute, PlaneGeometry } from 'three';
import { describe, expect, it } from 'vitest';
import { buildBody } from '../src/office/figure/body/body';
import { standardLook } from '../src/office/figure/look';
import { bones } from '../src/office/figure/skeleton';
import { randomOf } from '../src/office/random';
import { Kit } from '../src/office/scene/kit';
import { pack, type Packed } from '../src/office/scene/packed';
import {
  Cloud,
  drawCount,
  drawSteps,
  surfaceOf,
  zoomOfByte,
  kind,
  type Spread,
} from '../src/office/views/dots/cloud';
import { bodyDots } from '../src/office/views/dots/body';
import { partCloud } from '../src/office/views/dots/office';

const spread: Spread = {
  finest: 0.05,
  widest: 0.3,
  pixelsApart: 4,
  size: 1.25,
  brightness: (tone) => tone,
  lamp: true,
  underside: false,
  tag: () => 0,
};

function painted(geometry: PlaneGeometry | BoxGeometry): Packed {
  const count = geometry.getAttribute('position').count;
  geometry.setAttribute('color', new BufferAttribute(new Float32Array(count * 3).fill(0.5), 3));
  return pack(geometry);
}

// lies flat at height 1, two by one metres
const floorPlate = () => painted(new PlaneGeometry(2, 1).rotateX(-Math.PI / 2).translate(0, 1, 0));

function cloudOf(packed: Packed, key = 'dots:test'): Packed {
  const cloud = new Cloud();
  cloud.surface(surfaceOf(packed), spread, randomOf(key));
  return cloud.pack();
}

const arrayOf = (packed: Packed, name: string) =>
  packed.attributes.find((one) => one.name === name)!.array;

// every point as one line, to compare sets of points
function points(packed: Packed): string[] {
  const [position, look] = [arrayOf(packed, 'position'), arrayOf(packed, 'look')];
  return Array.from({ length: look.length / 4 }, (_, i) =>
    [...position.slice(i * 3, i * 3 + 3), ...look.slice(i * 4, i * 4 + 4)].join(),
  ).sort();
}

describe('cloud', () => {
  it('points_lie_on_their_surface', () => {
    const position = arrayOf(cloudOf(floorPlate()), 'position');
    expect(position.length / 3).toBeGreaterThan(300);
    for (let i = 0; i < position.length; i += 3) {
      expect(Math.abs(position[i]!)).toBeLessThanOrEqual(1);
      expect(position[i + 1]).toBeCloseTo(1, 5);
      expect(Math.abs(position[i + 2]!)).toBeLessThanOrEqual(0.5);
    }
  });

  it('points_keep_the_side_they_face', () => {
    const facing = arrayOf(cloudOf(floorPlate()), 'facing');
    expect([...facing.slice(0, 3)]).toEqual([0, 127, 0]);
  });

  it('faces_turned_down_get_no_points', () => {
    const under = painted(new PlaneGeometry(2, 1).rotateX(Math.PI / 2));
    expect(arrayOf(cloudOf(under), 'position')).toHaveLength(0);
  });

  it('far_picture_draws_a_part', () => {
    const look = arrayOf(cloudOf(floorPlate()), 'look');
    const steps = drawSteps(look as Uint8Array);
    const total = look.length / 4;
    const far = drawCount(steps, 30);
    expect(far).toBeGreaterThan(0);
    expect(far).toBeLessThan(total / 2);
    expect(drawCount(steps, 60)).toBeGreaterThan(far);
    expect(drawCount(steps, 1000)).toBe(total);
    // what is drawn are exactly the points that show at this zoom
    for (let i = 0; i < total; i += 1)
      expect(zoomOfByte(look[i * 4 + 2]!) * 0.85 < 30).toBe(i < far);
  });

  it('sorting_loses_no_point', () => {
    const cloud = new Cloud();
    const random = randomOf('dots:loose');
    const expected: string[] = [];
    for (let i = 0; i < 20_000; i += 1) {
      const from = random() * 400;
      cloud.add(i, 0, 0, 0, 0, 0, 1, 1, from, i % 4);
      expected.push(`${i},${i % 4}`);
    }
    const packed = cloud.pack();
    const [position, look] = [arrayOf(packed, 'position'), arrayOf(packed, 'look')];
    const found = Array.from({ length: 20_000 }, (_, i) => `${position[i * 3]},${look[i * 4 + 3]}`);
    expect(found.sort()).toEqual(expected.sort());
    for (let i = 1; i < 20_000; i += 1)
      expect(look[i * 4 + 2]).toBeGreaterThanOrEqual(look[(i - 1) * 4 + 2]!);
  });

  it('same_part_gives_the_same_points', () => {
    const plate = floorPlate();
    expect(points(cloudOf(plate))).toEqual(points(cloudOf(plate)));
    expect(points(cloudOf(plate, 'dots:other'))).not.toEqual(points(cloudOf(plate)));
  });

  it('points_keep_apart', () => {
    const position = arrayOf(cloudOf(floorPlate()), 'position');
    let closest = 1;
    for (let one = 0; one < position.length; one += 3)
      for (let other = one + 3; other < position.length; other += 3)
        closest = Math.min(
          closest,
          Math.hypot(
            position[one]! - (position[other] as number),
            position[one + 2]! - (position[other + 2] as number),
          ),
        );
    expect(closest).toBeGreaterThanOrEqual(0.05 - 1e-6);
  });

  it('lines_get_more_points_close_up', () => {
    const cloud = new Cloud();
    cloud.line([0, 0, 0, 1, 0, 0], 0, 0.5, false);
    const look = arrayOf(cloud.pack(), 'look');
    const steps = drawSteps(look as Uint8Array);
    expect(drawCount(steps, 1)).toBe(11);
    expect(drawCount(steps, 1000)).toBe(81);
  });

  it('every_body_point_knows_its_bone', () => {
    const body = buildBody(standardLook('any', 'cto'), '0');
    const packed = bodyDots(body, '0');
    const look = arrayOf(packed, 'look');
    const perBone = bones.map(() => 0);
    for (let i = 3; i < look.length; i += 4) perBone[look[i]!]! += 1;
    expect(Math.min(...perBone)).toBeGreaterThan(100);
    expect(perBone.reduce((sum, one) => sum + one)).toBe(look.length / 4);
    // the head is denser than the chest, which is more than twice as large
    expect(perBone[2]).toBeGreaterThan(perBone[1]! / 2);
    const steps = drawSteps(look as Uint8Array);
    expect(drawCount(steps, 40)).toBeLessThan(drawCount(steps, 400));
    expect(points(bodyDots(body, '0'))).toEqual(points(packed));
  });
});

// brightness of the points of one kind, 1 is near
function brightOf(kit: Kit, wanted: number): number[] {
  const look = arrayOf(partCloud(kit.finish(), 'test'), 'look');
  return Array.from({ length: look.length / 4 }, (_, i) => i)
    .filter((i) => look[i * 4 + 3] === wanted)
    .map((i) => look[i * 4]! / 127);
}

describe('contrast of the furniture', () => {
  it('edges_are_drawn_close_to_near', () => {
    const edges = brightOf(new Kit().line([0, 0, 0], [1, 0, 0], 0.34), kind.edge);
    expect(Math.min(...edges)).toBeGreaterThan(0.85);
  });

  it('cloth_reads_against_the_floor', () => {
    const cloth = brightOf(new Kit().box(0, 0, 0, 1, 1, 1, 0.5, { finish: 'cloth' }), kind.form);
    expect(Math.min(...cloth)).toBeGreaterThan(0.4);
  });
});
