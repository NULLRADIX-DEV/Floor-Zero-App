import { PlaneGeometry } from 'three';
import { describe, expect, it } from 'vitest';
import { Kit, type Part } from '../src/office/scene/kit';
import { pack, unpack } from '../src/office/scene/packed';
import { books, leaf, mug } from '../src/office/scene/small';
import { linear } from '../src/office/tone';
import { between, randomOf } from '../src/office/random';

const meshOf = (part: Part, finish = 'matte', small = false) => {
  const mesh = part.meshes.find((one) => one.finish === finish && one.small === small);
  if (!mesh) throw new Error(`no mesh ${finish} ${small}`);
  return unpack(mesh.geometry);
};

const boundsOf = (part: Part) => {
  const geometry = meshOf(part);
  geometry.computeBoundingBox();
  return geometry.boundingBox!;
};

const lineEnds = (part: Part) =>
  part.lines ? unpack(part.lines).getAttribute('position').count : 0;

describe('kit', () => {
  it('place_and_turn_reach_the_geometry', () => {
    const kit = new Kit();
    kit.at({ x: 2, z: 3, yaw: Math.PI / 2 }, () => {
      kit.at({ x: 1, y: 0.5, size: 2 }, () => kit.box(0, 0, 0, 0.5, 0.25, 0.1, 0.5));
    });
    const { min, max } = boundsOf(kit.finish());
    expect([(min.x + max.x) / 2, min.y, (min.z + max.z) / 2]).toEqual([
      expect.closeTo(2),
      expect.closeTo(0.5),
      expect.closeTo(2),
    ]);
    expect([max.x - min.x, max.y - min.y, max.z - min.z]).toEqual([
      expect.closeTo(0.2),
      expect.closeTo(0.5),
      expect.closeTo(1),
    ]);
  });

  it('tone_is_stored_linear', () => {
    const kit = new Kit();
    kit.box(0, 0, 0, 1, 1, 1, 0.5);
    kit.box(0, 0, 0, 1, 1, 1, 0.5, { finish: 'glow' });
    const part = kit.finish();
    expect(meshOf(part).getAttribute('color').getX(0)).toBeCloseTo(linear(0.5));
    expect(meshOf(part, 'glow').getAttribute('color').getX(0)).toBeCloseTo(0.5);
  });

  it('edges_follow_the_crease', () => {
    const edges = (crease?: number) => {
      const kit = new Kit();
      kit.box(0, 0, 0, 1, 1, 1, 0.5, { crease });
      return lineEnds(kit.finish());
    };
    expect(edges()).toBe(24);
    expect(edges(100)).toBe(0);
    const bare = new Kit();
    bare.box(0, 0, 0, 1, 1, 1, 0.5, { edge: 0 });
    expect(bare.finish().lines).toBeNull();
  });

  it('edges_carry_light_and_minor', () => {
    const kit = new Kit();
    kit.small(0, 0, 0, 1, 1, 1, 0.5);
    kit.line([0, 0, 0], [0, 1, 0], 0.25);
    const e = unpack(kit.finish().lines!).getAttribute('e');
    expect([e.getX(0), e.getY(0)]).toEqual([expect.closeTo(0.34), 1]);
    expect([e.getX(e.count - 1), e.getY(e.count - 1)]).toEqual([0.25, 0]);
  });

  it('small_parts_throw_no_shadow', () => {
    const kit = new Kit();
    kit.box(0, 0, 0, 0.1, 0.1, 0.1, 0.5);
    kit.small(0, 0, 0, 1, 1, 1, 0.5);
    kit.box(0, 0, 0, 1, 1, 1, 0.5);
    expect(
      kit
        .finish()
        .meshes.map((mesh) => mesh.small)
        .sort(),
    ).toEqual([false, true]);
  });

  it('every_shape_can_be_merged', () => {
    const kit = new Kit();
    kit.soft(0, 0, 0, 1, 0.2, 0.5, 0.3, 0.05, { finish: 'matte' });
    kit.cylinder(0, 0, 0, 0.2, 0.3, 0.5, 0.3, { open: true, minor: false });
    kit.ball(0, 0, 0, 0.3, 0.3, { stretch: [1, 0.5, 1], sides: 8, steps: 6 });
    kit.ring(0, 0, 0, 0.3, 0.02, 0.3);
    kit.turned(
      [
        [0, 0],
        [0.3, 0.1],
        [0, 0.2],
      ],
      0,
      0,
      0,
      0.3,
    );
    kit.tube(
      [
        [0, 0, 0],
        [0, 1, 0],
        [1, 1, 0],
      ],
      0.02,
      0.3,
    );
    kit.plane(0, 1, 0, 1, 1, 0.3);
    kit.add(new PlaneGeometry(1, 1), 0.3);
    const part = kit.finish();
    expect(part.meshes).toHaveLength(1);
    const geometry = meshOf(part);
    expect(Object.keys(geometry.attributes).sort()).toEqual(['color', 'normal', 'position']);
  });

  it('lamp_knows_its_owner', () => {
    const kit = new Kit();
    kit.at({ x: 4, z: 5, yaw: Math.PI }, () => {
      kit.cone(0, 1, -0.2, 0.1, 0.3, 0.4);
      kit.light({ x: 0, z: -0.2, radius: 0.85, strength: 0.9, channel: 'lamp', owner: 'backend' });
    });
    kit.cone(0, 2, 0, 0.1, 0.3, 0.4);
    kit.light({ x: 0, z: 0, radius: 2, strength: 0.8, channel: 'ceiling' });
    const part = kit.finish();
    const [lamp] = part.lights;
    expect(lamp).toMatchObject({ owner: 'backend', channel: 'lamp' });
    expect([lamp!.x, lamp!.z, lamp!.yaw]).toEqual([
      4,
      expect.closeTo(5.2),
      expect.closeTo(Math.PI),
    ]);
    const cones = unpack(part.cones!.geometry);
    const half = cones.getAttribute('position').count / 2;
    expect(part.cones!.spans).toEqual([{ owner: 'backend', start: 0, count: half }]);
    expect(cones.getAttribute('on').getX(0)).toBe(1);
    const t = cones.getAttribute('t');
    const y = cones.getAttribute('position');
    expect(t.getX(0)).toBeCloseTo(0);
    expect(y.getY(0)).toBeCloseTo(1);
  });

  it('screens_leds_and_tree_are_placed_in_the_world', () => {
    const kit = new Kit();
    kit.at({ x: 10, z: 2, yaw: Math.PI / 2 }, () => {
      kit.at({ y: 1, pitch: 0.06 }, () => {
        kit.screen('editor', 0, 0, 1, 0.6, 0.4, { yaw: Math.PI, owner: 'backend' });
      });
      kit.screen('game', 0, 1, 0, 0.5, 0.4, { pitch: -0.2 });
      kit.led(0, 1, 1);
      kit.tip(0, 2, 0);
      kit.branch([0, 0, 0], [0, 2, 1]);
    });
    const part = kit.finish();
    const [first, second] = part.screens;
    expect(first).toMatchObject({
      kind: 'editor',
      owner: 'backend',
      pitch: 0,
      width: 0.6,
      height: 0.4,
    });
    expect(first!.yaw).toBeCloseTo((3 * Math.PI) / 2);
    expect(first!.x).toBeCloseTo(11, 1);
    expect(second).toMatchObject({ kind: 'game', owner: null, pitch: -0.2 });
    expect([...part.leds]).toEqual([11, 1, expect.closeTo(2)]);
    expect([...part.tips]).toEqual([10, 2, 2]);
    expect([...part.branches]).toEqual([10, 0, 2, 11, 2, expect.closeTo(2)]);
  });

  it('packed_and_unpacked_are_equal', () => {
    const geometry = new PlaneGeometry(1, 2, 3, 4);
    const packed = pack(geometry);
    const normal = packed.attributes.find((one) => one.name === 'normal')!;
    expect(normal.array).toBeInstanceOf(Int8Array);
    expect([normal.size, normal.normalized]).toEqual([4, true]);
    const back = unpack(packed);
    expect([...back.index!.array]).toEqual([...geometry.index!.array]);
    for (const name of ['position', 'uv'])
      expect([...back.getAttribute(name).array]).toEqual([...geometry.getAttribute(name).array]);
    const turned = back.getAttribute('normal');
    expect([turned.getX(0), turned.getY(0), turned.getZ(0)]).toEqual([0, 0, 1]);
  });
});

const size = (part: Part) => {
  const { min, max } = boundsOf(part);
  return [max.x - min.x, max.y - min.y, max.z - min.z].map((one) => Number(one.toFixed(3)));
};

const widestAt = (geometry: ReturnType<typeof unpack>, height: number) => {
  const points = geometry.getAttribute('position');
  let widest = 0;
  for (let index = 0; index < points.count; index += 1)
    if (Math.abs(points.getY(index) - height) < 1e-4)
      widest = Math.max(widest, Math.hypot(points.getX(index), points.getZ(index)));
  return Number(widest.toFixed(3));
};

describe('shapes of the kit', () => {
  const rounded = (...values: number[]) => values.map((one) => Number(one.toFixed(3)));
  const [cos, sin] = [Math.cos(0.5), Math.sin(0.5)];

  it('turn_tilts_the_shape', () => {
    const turned = (turn: [number, number, number]) => {
      const kit = new Kit();
      kit.box(0, 0, 0, 1, 1, 0.2, 0.5, { turn });
      return size(kit.finish());
    };
    expect(turned([0, 0.5, 0])).toEqual(rounded(cos + 0.2 * sin, 1, sin + 0.2 * cos));
    expect(turned([0.5, 0, 0])).toEqual(rounded(1, cos + 0.2 * sin, sin + 0.2 * cos));
    expect(turned([0, 0, 0.5])).toEqual(rounded(cos + sin, sin + cos, 0.2));
  });

  it('stretch_scales_the_shape', () => {
    const kit = new Kit();
    kit.ball(0, 0, 0, 1, 0.5, { sides: 16, steps: 8, stretch: [1, 0.5, 2] });
    expect(size(kit.finish())).toEqual([2, 1, 4]);
  });

  it('cylinder_and_cone_keep_bottom_and_top', () => {
    const kit = new Kit();
    kit.cylinder(0, 0, 0, 0.3, 0.1, 1, 0.5, { minor: false });
    kit.cone(0, 1, 0, 0.15, 0.4, 1);
    const part = kit.finish();
    const solid = meshOf(part);
    expect([widestAt(solid, 0), widestAt(solid, 1)]).toEqual([0.3, 0.1]);
    const cone = unpack(part.cones!.geometry);
    expect([widestAt(cone, 0), widestAt(cone, 1)]).toEqual([0.4, 0.15]);
  });

  it('shadow_ends_below_13_centimetres', () => {
    const small = (radius: number) => {
      const kit = new Kit();
      const side = (radius * 2) / Math.sqrt(3);
      kit.box(0, 0, 0, side, side, side, 0.5);
      return kit.finish().meshes[0]!.small;
    };
    expect([small(0.12), small(0.14)]).toEqual([true, false]);
  });

  it('edges_start_above_28_degrees', () => {
    const ends = (sides: number) => {
      const kit = new Kit();
      kit.cylinder(0, 0, 0, 1, 1, 1, 0.5, { sides });
      return lineEnds(kit.finish());
    };
    // 45 degrees draw the upright edges too, 22.5 degrees only the two rims
    expect([ends(8), ends(16)]).toEqual([48, 64]);
  });

  it('light_turns_with_the_kit', () => {
    const kit = new Kit();
    kit.at({ yaw: 0.5 }, () => {
      kit.light({ x: 1, z: 0, radius: 1, strength: 1, channel: 'ceiling', yaw: 0.3, stretch: 2 });
    });
    const [light] = kit.finish().lights;
    expect(rounded(light!.x, light!.z, light!.yaw!)).toEqual(rounded(cos, -sin, 0.8));
    expect(light!.stretch).toBe(2);
  });
});

describe('small things', () => {
  it('mug_holds_its_drink', () => {
    const kit = new Kit();
    mug(kit, 0, 0, 0);
    const tones = kit
      .finish()
      .meshes.flatMap((mesh) => [...unpack(mesh.geometry).getAttribute('color').array]);
    expect(tones.some((one) => Math.abs(one - linear(0.06)) < 1e-6)).toBe(true);
  });

  it('leaf_is_hollow_and_bent', () => {
    const kit = new Kit();
    leaf(kit, 0.2, 1, 0.5);
    const part = kit.finish();
    const { min, max } = (() => {
      const geometry = meshOf(part, 'leaf');
      geometry.computeBoundingBox();
      return geometry.boundingBox!;
    })();
    expect(max.y).toBeGreaterThan(0.02);
    expect(min.y).toBeLessThan(-0.15);
    expect(max.z - min.z).toBeCloseTo(1);
  });

  it('books_use_chance_like_the_reference', () => {
    const kit = new Kit();
    books(kit, randomOf('books'), 0, 0, 0, 2);
    const expected = randomOf('books');
    const tones = [0, 1].map(() => {
      between(expected, 0.022, 0.045);
      between(expected, 0.17, 0.23);
      between(expected, 0.12, 0.16);
      for (let skipped = 0; skipped < 3; skipped += 1) expected();
      return linear(between(expected, 0.12, 0.8));
    });
    const colors = new Set(
      kit.finish().meshes.flatMap((mesh) => [...unpack(mesh.geometry).getAttribute('color').array]),
    );
    for (const one of tones) expect([...colors].some((c) => Math.abs(c - one) < 1e-6)).toBe(true);
  });
});
