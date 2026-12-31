import { createHash } from 'node:crypto';
import {
  Mesh,
  MeshBasicMaterial,
  Raycaster,
  Vector3,
  type BufferAttribute,
  type BufferGeometry,
} from 'three';
import { describe, expect, it } from 'vitest';
import { buildBody } from '../src/office/figure/body/body';
import { loft, type Ring } from '../src/office/figure/body/shape';
import { standardLook } from '../src/office/figure/look';
import { bones } from '../src/office/figure/skeleton';
import { unpack } from '../src/office/scene/packed';
import { linear } from '../src/office/tone';
import type { Extra, FigureLook, Hair, Top } from '../src/office/state';

const hairs: Hair[] = ['short', 'long', 'curly', 'bun', 'pony', 'cap', 'scarf', 'bald'];
const tops: Top[] = ['shirt', 'tee', 'hoodie', 'sweater', 'blazer'];
const extras: Extra[] = ['none', 'glasses', 'beard', 'phones'];

const base: FigureLook = standardLook('any', 'cto');
const combinations = hairs.flatMap((hair) =>
  tops.flatMap((top) => extras.map((extra): FigureLook => ({ ...base, hair, top, extra }))),
);

const built = (look: FigureLook, seedKey = '9') => unpack(buildBody(look, seedKey));
const triangles = (body: BufferGeometry) => body.index!.count / 3;

// each combination is built once, however many tests look at it
const made = new Map<FigureLook, BufferGeometry>();
function bodyOf(look: FigureLook): BufferGeometry {
  if (!made.has(look)) made.set(look, built(look));
  return made.get(look)!;
}
const wearing = (hair: Hair) => combinations.filter((look) => look.hair === hair);

// the same for the same places, and quicker than joining the numbers
function placesOf(body: BufferGeometry): string {
  const places = Float32Array.from(body.getAttribute('position').array, (value) => value + 0);
  return createHash('sha256').update(places).digest('hex');
}

// where a bone stands in the rest pose
function heightOf(index: number): number {
  const bone = bones[index]!;
  return bone.y + (bone.parent < 0 ? 0 : heightOf(bone.parent));
}

const boneOf = (name: string) => bones.findIndex((bone) => bone.name === name);

function originOf(index: number): Vector3 {
  const { x, y, z, parent } = bones[index]!;
  const own = new Vector3(x, y, z);
  return parent < 0 ? own : own.add(originOf(parent));
}

// the body in the world, standing in the rest pose
function atRest(look: FigureLook, seedKey = '1'): BufferGeometry {
  const body = built(look, seedKey);
  const position = body.getAttribute('position') as BufferAttribute;
  const index = body.getAttribute('skinIndex');
  const point = new Vector3();
  for (let vertex = 0; vertex < position.count; vertex += 1) {
    point.fromBufferAttribute(position, vertex).add(originOf(index.getX(vertex)));
    position.setXYZ(vertex, point.x, point.y, point.z);
  }
  body.computeBoundingSphere();
  return body;
}

// what a look from there meets first, only front sides count
function seen(body: BufferGeometry, from: Vector3, towards: Vector3) {
  const ray = new Raycaster(from, towards.clone().normalize());
  const hit = ray.intersectObject(new Mesh(body, new MeshBasicMaterial()))[0];
  if (!hit) return null;
  return { tone: body.getAttribute('color').getX(hit.face!.a), ...hit };
}

function volume(geometry: BufferGeometry): number {
  const position = geometry.getAttribute('position') as BufferAttribute;
  const index = geometry.getIndex()!;
  const corners = [new Vector3(), new Vector3(), new Vector3()] as const;
  let sum = 0;
  for (let start = 0; start < index.count; start += 3) {
    corners.forEach((corner, at) => corner.fromBufferAttribute(position, index.getX(start + at)));
    sum += corners[0].dot(corners[1].clone().cross(corners[2])) / 6;
  }
  return sum;
}

// the vertices of one bone, places counted from it
function partOf(body: BufferGeometry, name: string) {
  const position = body.getAttribute('position');
  const index = body.getAttribute('skinIndex');
  const color = body.getAttribute('color');
  const found: { x: number; y: number; z: number; tone: number }[] = [];
  for (let vertex = 0; vertex < position.count; vertex += 1)
    if (index.getX(vertex) === boneOf(name))
      found.push({
        x: position.getX(vertex),
        y: position.getY(vertex),
        z: position.getZ(vertex),
        tone: color.getX(vertex),
      });
  return found;
}

const tonesIn = (vertices: { tone: number }[]) =>
  [...new Set(vertices.map(({ tone }) => tone.toFixed(5)))].sort();
const toned = (...values: number[]) => values.map((value) => linear(value).toFixed(5)).sort();

const plain: FigureLook = {
  hair: 'short',
  hairTone: 0.1,
  skin: 0.8,
  cloth: 0.65,
  width: 1,
  top: 'shirt',
  extra: 'none',
};
const skin = linear(0.8 * 0.9);

const headAt = originOf(boneOf('head'));
const face = headAt.y + 0.174;
const front = (x: number, y: number) => [new Vector3(x, y, 2), new Vector3(0, 0, -1)] as const;
const behind = (x: number, y: number) => [new Vector3(x, y, -2), new Vector3(0, 0, 1)] as const;

describe('body', () => {
  it('faces_point_outwards', () => {
    const rings: Ring[] = [
      [0, 0.1, 0.1],
      [0.2, 0.1, 0.1],
    ];
    expect(volume(loft(rings))).toBeGreaterThan(0.004);
    expect(volume(loft([...rings].reverse()))).toBeGreaterThan(0.004);
    expect(volume(atRest(plain))).toBeGreaterThan(0.02);
  });

  it('skin_shows_in_the_face_and_hair_above_and_behind', () => {
    const body = atRest(plain);
    expect(seen(body, ...front(0.045, face - 0.025))!.tone).toBeCloseTo(skin, 5);
    expect(seen(body, ...front(0, face + 0.035))!.tone).toBeCloseTo(skin, 5);
    const above = seen(body, new Vector3(0.02, 3, -0.02), new Vector3(0, -1, 0))!;
    expect(above.tone).toBeLessThan(skin / 4);
    expect(seen(body, ...behind(0.02, face + 0.03))!.tone).toBeLessThan(skin / 4);
  });

  it('hair_has_strands', () => {
    const hair = partOf(built(plain), 'head').filter(({ tone }) => tone <= linear(0.1) * 1.3);
    expect(tonesIn(hair).length).toBeGreaterThan(20);
  });

  it('beard_grows_in_front', () => {
    const chin = face - 0.1;
    const bearded = atRest({ ...plain, hair: 'bald', extra: 'beard' });
    expect(seen(bearded, ...front(0.03, chin))!.tone).toBeCloseTo(linear(0.1 * 0.9), 5);
    // skull or neck, both are skin
    expect(seen(bearded, ...behind(0.03, chin))!.tone).toBeGreaterThan(skin * 0.8);
    const shaved = atRest({ ...plain, hair: 'bald' });
    expect(seen(shaved, ...front(0.03, chin))!.tone).toBeCloseTo(skin, 5);
  });

  it('nose_is_whole_seen_from_the_side', () => {
    const body = atRest(plain);
    for (const side of [-1, 1]) {
      const from = new Vector3(side, face - 0.017, headAt.z + 0.1165);
      const nose = seen(body, from, new Vector3(-side, 0, 0));
      expect(nose?.tone).toBeCloseTo(linear(0.8 * 0.9 * 0.97), 5);
    }
  });

  it('sleeves_and_trousers_have_their_tones', () => {
    const upperForearm = (look: FigureLook) =>
      partOf(built(look, '1'), 'foreRight').filter(({ y }) => y > -0.15 && y <= 0);
    expect(tonesIn(upperForearm({ ...plain, top: 'tee' }))).toEqual(toned(0.8 * 0.9 * 0.96));
    expect(tonesIn(upperForearm(plain))).toEqual(toned(0.65));
    expect(tonesIn(partOf(built(plain), 'thighLeft'))).toEqual(toned(0.15));
    expect(tonesIn(partOf(built({ ...plain, cloth: 0.3 }), 'thighLeft'))).toEqual(toned(0.34));
  });

  it('hands_mirror_each_other_with_thumbs_ahead', () => {
    const body = built(plain, '1');
    const hand = (name: string) => partOf(body, name).filter(({ y }) => y < -0.215);
    const left = hand('foreLeft');
    const right = hand('foreRight');
    expect(right.length).toBe(left.length);
    for (const one of left)
      expect(
        Math.min(...right.map((two) => Math.hypot(two.x + one.x, two.y - one.y, two.z - one.z))),
      ).toBeLessThan(1e-6);
    expect(Math.max(...left.map(({ z }) => z))).toBeGreaterThan(0.05);
    // the finger tips curl towards the body
    const tips = left.filter(({ y }) => y < -0.318);
    expect(tips.reduce((sum, { x }) => sum + x, 0) / tips.length).toBeLessThan(-0.01);
  });

  it('fingers_are_closed_at_the_tips', () => {
    const body = atRest(plain);
    for (const [name, side] of [
      ['foreLeft', 1],
      ['foreRight', -1],
    ] as const) {
      const fingers = [0, 1, 2, 3].map((finger) => [
        new Vector3(-side * 0.006, -0.305, -0.027 + finger * 0.018),
        new Vector3(
          -side * 0.017,
          -0.328 + Math.abs(finger - 1.6) * 0.006,
          -0.025 + finger * 0.0172,
        ),
      ]);
      fingers.push([
        new Vector3(-side * 0.006, -0.255, 0.046),
        new Vector3(-side * 0.012, -0.278, 0.05),
      ]);
      for (const [before, tip] of fingers) {
        const along = tip!.clone().sub(before!).normalize();
        const from = originOf(boneOf(name)).add(tip!).addScaledVector(along, 0.05);
        const hit = seen(body, from, along.clone().negate());
        expect(hit?.distance).toBeLessThan(0.056);
      }
    }
  });

  it('each_desk_wears_its_watch_and_shoes', () => {
    const wear = (seedKey: string) => {
      const body = built(plain, seedKey);
      const shoe = partOf(body, 'footLeft').filter(({ y }) => y < 0);
      return {
        watch: tonesIn(partOf(body, 'foreLeft')).includes(toned(0.08)[0]!),
        dark: tonesIn(shoe).includes(toned(0.1)[0]!),
      };
    };
    expect(wear('0')).toEqual({ watch: true, dark: false });
    expect(wear('1')).toEqual({ watch: false, dark: true });
    expect(wear('3')).toEqual({ watch: true, dark: true });
    expect(wear('ceo')).toEqual({ watch: true, dark: false });
  });

  it('top_ends_round_inside_the_hips', () => {
    for (const top of tops) {
      const hem = partOf(built({ ...plain, top }), 'chest').filter(({ y }) => y < -0.125);
      expect(hem.length).toBeGreaterThan(0);
      expect(Math.max(...hem.map(({ z }) => Math.abs(z)))).toBeLessThan(0.07);
    }
  });
  it.for(hairs)('every_hair_top_and_extra_builds %s', (hair) => {
    const counts = wearing(hair).map((look) => triangles(bodyOf(look)));
    expect(counts).toHaveLength(tops.length * extras.length);
    expect(Math.min(...counts)).toBeGreaterThan(2000);
  });

  it('every_kind_changes_the_body', () => {
    const distinct = new Set(combinations.map((look) => placesOf(bodyOf(look))));
    expect(distinct.size).toBe(hairs.length * tops.length * extras.length);
  });

  it('every_vertex_belongs_to_one_bone', () => {
    const body = built(standardLook('any', 'allrounder'));
    const index = body.getAttribute('skinIndex');
    const weight = body.getAttribute('skinWeight');
    const used = new Set<number>();
    for (let vertex = 0; vertex < index.count; vertex += 1) {
      expect([weight.getX(vertex), weight.getY(vertex), weight.getZ(vertex)]).toEqual([1, 0, 0]);
      used.add(index.getX(vertex));
    }
    expect([...used].sort((a, b) => a - b)).toEqual(bones.map((_, bone) => bone));
  });

  it.for(hairs)('body_stands_on_the_floor %s', (hair) => {
    for (const look of wearing(hair)) {
      const body = bodyOf(look);
      const position = body.getAttribute('position');
      const index = body.getAttribute('skinIndex');
      let lowest = Infinity;
      for (let vertex = 0; vertex < position.count; vertex += 1)
        lowest = Math.min(lowest, position.getY(vertex) + heightOf(index.getX(vertex)));
      expect(Math.abs(lowest)).toBeLessThan(0.01);
    }
  });

  it.for(hairs)('body_stays_below_its_triangles %s', (hair) => {
    const counts = wearing(hair).map((look) => triangles(bodyOf(look)));
    expect(Math.max(...counts)).toBeLessThanOrEqual(12_000);
  });

  // curls are the only hair that differs from person to person
  const curlySeeds = extras.flatMap((extra) =>
    ['person-', ''].map((prefix) => ({ extra, prefix })),
  );
  it.for(curlySeeds)(
    'curly_hoodie_stays_below_its_triangles $extra $prefix',
    ({ extra, prefix }) => {
      const curly: FigureLook = { ...base, hair: 'curly', extra, top: 'hoodie' };
      const counts = Array.from({ length: 40 }, (_, seed) =>
        triangles(built(curly, `${prefix}${seed}`)),
      );
      expect(Math.max(...counts)).toBeLessThanOrEqual(12_000);
    },
  );
});
