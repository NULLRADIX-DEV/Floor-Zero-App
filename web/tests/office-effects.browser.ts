import {
  BoxGeometry,
  BufferAttribute,
  Matrix4,
  Mesh,
  MeshBasicMaterial,
  PerspectiveCamera,
  Points,
  Scene,
  ShaderMaterial,
  Vector3,
  WebGLRenderer,
  type InstancedMesh,
} from 'three';
import { afterEach, describe, expect, it } from 'vitest';
import { pace } from '../src/motion/pace';
import { aim } from '../src/office/camera/projection';
import { Joint, poseSize } from '../src/office/figure/pose';
import { poses } from '../src/office/figure/poses';
import { pauseSpots } from '../src/office/floor/spots';
import { createBag } from '../src/office/scene/effects/bag';
import { createBall, reachOfArm } from '../src/office/scene/effects/ball';
import { createCity } from '../src/office/scene/effects/city';
import { houses } from '../src/office/scene/effects/cityHouses';
import { daylight } from '../src/office/scene/effects/daylight';
import { createGround } from '../src/office/scene/effects/ground';
import { createMemoryLights } from '../src/office/scene/effects/memoryLights';
import { createRacks } from '../src/office/scene/effects/racks';
import { createBursts } from '../src/office/scene/effects/bursts';
import { createStreams } from '../src/office/scene/effects/streams';
import { createShared } from '../src/office/scene/shared';
import { linear } from '../src/office/tone';
import type { Company, Figure } from '../src/office/sim/shapes';
import { figureAt } from './support/officeCamera';
import { companyWith, frameOf } from './support/officeCompany';
import { overviewCamera } from './support/officeScene';

const step = 1 / 60;
const tips = new Float32Array([24.4, 2.5, 3.7, 24.8, 2.2, 3.5]);
const leds = new Float32Array([29.4, 1, 1.4, 30.06, 1.2, 1.4]);

let renderer: WebGLRenderer | null = null;
afterEach(() => {
  renderer?.dispose();
  renderer?.forceContextLoss();
  renderer = null;
});

const spot = (id: string) => pauseSpots.find((one) => one.id === id)!;
const at = (id: string, spotId: string): Figure => {
  const one = spot(spotId);
  return figureAt(id, one.x, one.z, { spot: one, yaw: one.yaw });
};

// runs an effect from one second to another
function play(
  effect: { step(frame: ReturnType<typeof frameOf>): void },
  company: Company,
  from: number,
  to: number,
  over: Partial<ReturnType<typeof frameOf>> = {},
  each: (time: number) => void = () => {},
): number {
  let time = from;
  while (time < to - 1e-9) {
    time += step;
    effect.step(frameOf(company, { time, seconds: step, ...over }));
    each(time);
  }
  return time;
}

const pointsOf = (object: unknown) => object as Points<Points['geometry'], ShaderMaterial>;
const read = (object: unknown, name: string) =>
  pointsOf(object).geometry.getAttribute(name) as BufferAttribute;

// indices of the stream points still on their way
function flying(object: unknown): number[] {
  const time = pointsOf(object).material.uniforms.uClock!.value as number;
  const q = read(object, 'q');
  return Array.from({ length: q.count }, (_, index) => index).filter(
    (index) => time < q.getX(index) + q.getY(index),
  );
}

const headOf = (figure: Figure) => [figure.x, figure.y + 1.56, figure.z];
const spotOf = (object: unknown, name: string, index: number) => {
  const attribute = read(object, name);
  return [attribute.getX(index), attribute.getY(index), attribute.getZ(index)];
};
const near = (got: number[], wanted: number[]) =>
  got.forEach((value, axis) => expect(value).toBeCloseTo(wanted[axis]!, 3));

describe('effects', () => {
  it('stream_reaches_a_walking_person', () => {
    const streams = createStreams(createShared());
    const from = figureAt('a', 2, 2);
    const walking = figureAt('b', 10, 2) as { -readonly [K in keyof Figure]: Figure[K] };
    const company = companyWith(from, walking);
    streams.step(frameOf(company));
    streams.send('a', 'b');
    let points: number[] = [];
    play(streams, company, 0, 1, {}, (time) => {
      walking.z = 2 + time * 3;
    });
    streams.step(frameOf(company, { time: 1 + step }));
    points = flying(streams.object);
    expect(points).toHaveLength(130);
    for (const index of [points[0]!, points[129]!]) {
      near(spotOf(streams.object, 'position', index), headOf(from));
      near(spotOf(streams.object, 'b', index), headOf(walking));
    }
    streams.destroy();
  });

  it('many_messages_stay_calm', () => {
    const streams = createStreams(createShared());
    const company = companyWith(figureAt('a', 2, 2), figureAt('b', 10, 2), figureAt('c', 2, 12));
    const pairs = [
      ['a', 'b'],
      ['b', 'c'],
      ['c', 'a'],
    ] as const;
    let time = 0;
    for (let message = 0; message < 60; message += 1) {
      const [from, to] = pairs[message % 3]!;
      streams.send(from, to);
      time = play(streams, company, time, time + step);
    }
    // six go as they come, then one stream per pair is enough
    expect(flying(streams.object).length).toBeLessThanOrEqual(6 * 130);
    streams.destroy();
  });

  const crowd = (count: number) =>
    Array.from({ length: count }, (_, index) => figureAt(`p${index}`, 2 + index * 3, 2 + index));
  // how many points run between these two figures, in this direction
  const between = (object: unknown, from: Figure, to: Figure) =>
    flying(object).filter((index) =>
      [...spotOf(object, 'position', index), ...spotOf(object, 'b', index)].every(
        (value, axis) => Math.abs(value - [...headOf(from), ...headOf(to)][axis]!) < 0.001,
      ),
    ).length;

  // the rings that are open: when each started and where
  const rings = (streams: { object: unknown }) => {
    const points = (streams.object as Points).children[0] as Points;
    const clock = pointsOf(streams.object).material.uniforms.uClock!.value as number;
    const start = read(points, 'start');
    return Array.from({ length: start.count }, (_, index) => ({
      index,
      from: start.getX(index),
    })).filter(({ from }) => from > -99 && clock - from >= 0 && clock - from < pace.streamLength);
  };

  // sends by the clock and looks at every arrival and every ring until all is quiet
  function flood(count: number, sends: (at: number) => readonly (readonly [number, number])[]) {
    const streams = createStreams(createShared());
    const people = crowd(count);
    const company = companyWith(...people);
    const wanted = new Set<string>();
    const reached = new Set<string>();
    const bare: string[] = [];
    const cut: number[] = [];
    let open: ReturnType<typeof rings> = [];
    let time = 0;
    for (let tick = 0; tick < 60 * 30; tick += 1) {
      for (const [from, to] of sends(tick)) {
        streams.send(`p${from}`, `p${to}`);
        wanted.add(`p${to}`);
      }
      time += step;
      streams.step(frameOf(company, { time, seconds: step }));
      const now = rings(streams);
      const clock = pointsOf(streams.object).material.uniforms.uClock!.value as number;
      for (const ring of open) {
        if (clock - ring.from >= pace.streamLength - step) continue;
        if (!now.some((one) => one.index === ring.index && one.from === ring.from)) cut.push(tick);
      }
      open = now;
      for (const id of streams.landed()) {
        reached.add(id);
        const goal = headOf(company.figure(id)!);
        const has = flying(streams.object).some((index) =>
          spotOf(streams.object, 'b', index).every((v, axis) => Math.abs(v - goal[axis]!) < 0.001),
        );
        if (!has) bare.push(id);
      }
    }
    streams.destroy();
    return { wanted, reached, bare, cut };
  }

  const pairOf = (message: number, count: number): [number, number] => [
    message % count,
    (message * 7 + 5) % count,
  ];

  it.each([
    ['a_hundred_at_once', 31, (tick: number) => (tick ? 0 : 100)],
    ['ten_a_second', 31, (tick: number) => (tick < 600 && tick % 6 === 0 ? 1 : 0)],
    ['more_people_than_streams', 120, (tick: number) => (tick ? 0 : 120)],
  ] as const)('every_arrival_keeps_its_stream_and_ring_%s', (_, count, many) => {
    let sent = 0;
    const { wanted, reached, bare, cut } = flood(count, (tick) =>
      Array.from({ length: many(tick) }, () => pairOf(sent++, count)),
    );
    expect([...wanted].filter((id) => !reached.has(id))).toEqual([]);
    expect(bare).toEqual([]);
    expect(cut).toEqual([]);
  });

  it('busy_messages_join_the_flight_to_the_same_person', () => {
    const streams = createStreams(createShared());
    const people = crowd(4);
    const company = companyWith(...people);
    for (let message = 0; message < 7; message += 1) streams.send('p0', 'p1');
    let time = play(streams, company, 0, step);
    expect(flying(streams.object)).toHaveLength(6 * 130);
    streams.send('p2', 'p1');
    time = play(streams, company, time, time + step);
    expect(flying(streams.object)).toHaveLength(6 * 130);
    streams.send('p2', 'p3');
    time = play(streams, company, time, time + step);
    expect(between(streams.object, people[2]!, people[3]!)).toBe(130);
    // a second later the same person gets a stream again
    time = play(streams, company, time, 1.5);
    const before = flying(streams.object).length;
    streams.send('p0', 'p1');
    play(streams, company, time, time + step);
    expect(flying(streams.object)).toHaveLength(before + 130);
    streams.destroy();
  });

  it('stream_ends_at_the_head_that_is_drawn', () => {
    const streams = createStreams(createShared());
    streams.aim((id, out) => (id === 'b' ? (out.set(10.1, 1.7, 2.2), true) : false));
    const from = figureAt('a', 2, 2);
    const company = companyWith(from, figureAt('b', 10, 2));
    streams.send('a', 'b');
    play(streams, company, 0, step);
    const point = flying(streams.object)[0]!;
    near(spotOf(streams.object, 'b', point), [10.1, 1.7, 2.2]);
    near(spotOf(streams.object, 'position', point), headOf(from));
    streams.destroy();
  });

  it('stream_follows_both_ends_and_keeps_a_lost_one', () => {
    const streams = createStreams(createShared());
    const sender = figureAt('a', 2, 2, { seated: 1 }) as {
      -readonly [K in keyof Figure]: Figure[K];
    };
    const receiver = figureAt('b', 10, 2);
    streams.send('a', 'b');
    let time = play(streams, companyWith(sender, receiver), 0, 0.5, {}, (now) => {
      sender.x = 2 + now * 2;
    });
    time = play(streams, companyWith(sender, receiver), time, time + step);
    const point = flying(streams.object)[0]!;
    near(spotOf(streams.object, 'position', point), [sender.x, 1.18, 2]);
    time = play(streams, companyWith(sender), time, time + 0.2);
    near(spotOf(streams.object, 'b', point), headOf(receiver));
    streams.send('a', 'nobody');
    streams.send('nobody', 'a');
    play(streams, companyWith(sender), time, time + step);
    expect(flying(streams.object)).toHaveLength(130);
    streams.destroy();
  });

  it('stream_clock_stays_fine_in_an_office_that_stays_open', () => {
    const streams = createStreams(createShared());
    const company = companyWith(figureAt('a', 2, 2), figureAt('b', 10, 2));
    streams.send('a', 'b');
    play(streams, company, 0, 5);
    streams.send('a', 'b');
    play(streams, company, 200000, 200000 + step);
    expect(pointsOf(streams.object).material.uniforms.uClock!.value).toBeLessThan(1);
    expect(flying(streams.object)).toHaveLength(130);
    streams.destroy();
  });

  it('streams_can_be_switched_off', () => {
    const streams = createStreams(createShared());
    const company = companyWith(figureAt('a', 2, 2), figureAt('b', 10, 2));
    const shown = () => pointsOf(streams.object).material.uniforms.uShown!.value as number;
    streams.send('a', 'b');
    let time = play(streams, company, 0, 0.5);
    expect(shown()).toBe(1);
    streams.show(false);
    time = play(streams, company, time, time + step);
    expect(shown()).toBeGreaterThan(0.5);
    time = play(streams, company, time, time + 3);
    expect(streams.object.visible).toBe(false);
    streams.send('a', 'b');
    time = play(streams, company, time, time + step);
    expect(flying(streams.object)).toEqual([]);
    streams.show(true);
    streams.send('a', 'b');
    time = play(streams, company, time, time + 1);
    expect(streams.object.visible).toBe(true);
    expect(flying(streams.object)).toHaveLength(130);
    streams.destroy();
  });

  it('ball_meets_the_bat', () => {
    const ball = createBall();
    const company = companyWith(at('a', 'table-tennis-1'), at('b', 'table-tennis-2'));
    const left = spot('table-tennis-1').x;
    const right = spot('table-tennis-2').x;
    // the arm swings forward through the middle, asked of the pose itself
    const armOf = (time: number, seed: number) => {
      const pose = new Float32Array(poseSize);
      poses.pingPong(pose, time, seed);
      return pose[Joint.armRightTwist]!;
    };
    const fine = 1 / 2000;
    const hits: number[][] = [[], []];
    for (const seed of [0, 1])
      for (let time = 2; time < 6; time += fine)
        if (armOf(time, seed) < 0 && armOf(time + fine, seed) >= 0) hits[seed]!.push(time);
    expect(hits[0]!.length).toBeGreaterThan(1);
    expect(hits[1]!.length).toBeGreaterThan(1);
    hits.forEach((times, seed) => {
      for (const time of times) {
        ball.step(frameOf(company, { time, seconds: 0 }));
        expect(ball.object.position.x).toBeCloseTo(
          seed ? right - reachOfArm : left + reachOfArm,
          1,
        );
        // beside the right hand of whoever hits
        const hand = spot('table-tennis-1').z + (seed ? -0.21 : 0.21);
        expect(Math.abs(ball.object.position.z - hand)).toBeLessThan(0.07);
      }
    });
    let last = ball.object.position.clone();
    play(ball, company, 6, 12, {}, (time) => {
      if (time > 6.1) expect(ball.object.position.distanceTo(last)).toBeLessThan(0.08);
      last = ball.object.position.clone();
    });
    ball.destroy();
  });

  it('ball_comes_and_goes_softly', () => {
    const ball = createBall();
    const two = companyWith(at('a', 'table-tennis-1'), at('b', 'table-tennis-2'));
    const one = companyWith(at('a', 'table-tennis-1'));
    let time = play(ball, one, 0, 1);
    expect(ball.object.visible).toBe(false);
    time = play(ball, two, time, time + step);
    expect(ball.object.scale.x).toBeLessThan(0.2);
    time = play(ball, two, time, time + 2);
    expect(ball.object.scale.x).toBeGreaterThan(0.99);
    time = play(ball, one, time, time + step);
    expect(ball.object.visible).toBe(true);
    play(ball, one, time, time + 3);
    expect(ball.object.visible).toBe(false);
    ball.destroy();
  });

  it('bag_swings_out', () => {
    const bag = new Mesh();
    const effect = createBag(bag);
    const boxing = companyWith(at('a', 'punching-bag'));
    const empty = companyWith();
    const angles: number[] = [];
    let time = play(effect, boxing, 0, 4, {}, () => angles.push(bag.rotation.x));
    // within one punch it goes out and comes back nearly upright
    const punch = angles.slice(-Math.round(1 / 1.5 / step));
    expect(Math.max(...punch) - Math.min(...punch)).toBeGreaterThan(0.1);
    expect(Math.min(...punch)).toBeLessThan(0.02);
    expect(Math.max(...angles)).toBeLessThan(0.2);
    const after: number[] = [];
    time = play(effect, empty, time, time + 4, {}, () => after.push(bag.rotation.x));
    // it swings to the other side and each swing is smaller
    expect(Math.min(...after)).toBeLessThan(-0.01);
    const largest = (from: number, to: number) =>
      Math.max(...after.slice(from / step, to / step).map(Math.abs));
    expect(largest(1, 2)).toBeLessThan(largest(0, 1));
    expect(largest(3, 4)).toBeLessThan(largest(1, 2));
    const whole = [...angles, ...after];
    const speeds = whole.slice(1).map((angle, index) => (angle - whole[index]!) / step);
    speeds.forEach((speed, index) => {
      expect(Math.abs(speed)).toBeLessThan(1);
      // a push, never a jolt
      if (index) expect(Math.abs(speed - speeds[index - 1]!)).toBeLessThan(0.15);
    });
    play(effect, empty, time, time + 12);
    expect(bag.rotation.x).toBe(0);
    effect.destroy();
  });

  it('bag_answers_the_fist', () => {
    const bag = new Mesh();
    const effect = createBag(bag);
    const angles: number[] = [];
    play(effect, companyWith(at('a', 'punching-bag')), 0, 6, {}, () => angles.push(bag.rotation.x));
    // how far the further arm is stretched, asked of the pose itself
    const stretch = (time: number) => {
      const pose = new Float32Array(poseSize);
      poses.box(pose, time, 0);
      return Math.max(pose[Joint.elbowLeft]!, pose[Joint.elbowRight]!);
    };
    const hits: number[] = [];
    const fine = 1 / 1000;
    for (let time = 2; time < 5; time += fine)
      if (stretch(time) > stretch(time - fine) && stretch(time) >= stretch(time + fine))
        if (stretch(time) > -0.6) hits.push(time);
    expect(hits.length).toBeGreaterThan(2);
    const angleAt = (time: number) => angles[Math.round(time / step) - 1]!;
    for (const hit of hits) {
      expect(angleAt(hit)).toBeLessThan(0.03);
      expect(angleAt(hit + 0.2) - angleAt(hit)).toBeGreaterThan(0.05);
    }
    effect.destroy();
  });

  it('tree_glows_and_calms_down', () => {
    const lights = createMemoryLights(createShared(), tips);
    const company = companyWith();
    const hot = () => pointsOf(lights.object).material.uniforms.uHot!.value as number;
    lights.step(frameOf(company));
    expect(hot()).toBe(0);
    lights.glow();
    lights.step(frameOf(company));
    expect(hot()).toBeLessThan(0.3);
    let most = 0;
    let time = play(lights, company, 0, 1, {}, () => (most = Math.max(most, hot())));
    expect(most).toBeGreaterThan(0.8);
    time = play(lights, company, time, time + 2);
    expect(hot()).toBeLessThan(most);
    play(lights, company, time, time + 8);
    expect(hot()).toBeLessThan(0.02);
    lights.destroy();
  });

  it('rack_clock_starts_over', () => {
    const racks = createRacks(createShared(), leds);
    racks.step(frameOf(companyWith(), { time: pace.clockWrap * 3 + 5 }));
    expect(pointsOf(racks.object).material.uniforms.uClock!.value).toBeCloseTo(5, 6);
    racks.destroy();
  });

  it('motion_off_is_quiet', () => {
    const shared = createShared();
    const bag = new Mesh();
    const streams = createStreams(shared);
    const lamps = createRacks(shared, leds);
    const lights = createMemoryLights(shared, tips);
    const ball = createBall();
    const punching = createBag(bag);
    const company = companyWith(
      at('a', 'table-tennis-1'),
      at('b', 'table-tennis-2'),
      at('c', 'punching-bag'),
    );
    const time = (object: unknown) => pointsOf(object).material.uniforms.uClock!.value as number;
    for (const effect of [streams, lamps, lights, ball, punching])
      effect.step(frameOf(company, { time: 3, motion: true }));
    lights.glow();
    streams.send('a', 'b');
    for (const effect of [streams, lamps, lights, ball, punching])
      play(effect, company, 3, 5, { motion: false });
    expect(streams.object.visible).toBe(false);
    expect(flying(streams.object)).toEqual([]);
    expect([time(lamps.object), time(lights.object)]).toEqual([3, 3]);
    expect(pointsOf(lights.object).material.uniforms.uHot!.value).toBe(0);
    expect(ball.object.visible).toBe(false);
    expect(bag.rotation.x).toBe(0);
  });

  it('city_is_one_call_from_every_side', () => {
    const shared = createShared();
    const city = createCity(shared);
    const mesh = city.object as InstancedMesh;
    const scene = new Scene().add(mesh);
    const company = companyWith();
    const matrixAt = (at: number) => {
      const place = new Matrix4();
      mesh.getMatrixAt(at, place);
      return place;
    };
    renderer = new WebGLRenderer();
    renderer.setSize(64, 36, false);
    const usual = { x: 17.4, y: 0, z: 16.6, distance: 80, polar: 0.92, spread: 0.23 };
    const lenses = [0, 1, 2, 3].map((turn) => ({ ...usual, azimuth: 0.62 + (turn * Math.PI) / 2 }));
    const drawn = lenses.map((lens) => {
      city.step(frameOf(company, { lens }));
      const camera = new PerspectiveCamera();
      aim(camera, lens, { width: 640, height: 360 }, { x: 0, y: 0 });
      renderer!.render(scene, camera);
      const { calls, triangles } = renderer!.info.render;
      expect([calls, triangles]).toEqual([1, mesh.count * 12]);
      const behind = Array.from({ length: mesh.count }, (_, at) => {
        const { elements } = matrixAt(at);
        const [x, z] = [lens.x - elements[12]!, lens.z - elements[14]!];
        return x * Math.sin(lens.azimuth) + z * Math.cos(lens.azimuth);
      }).filter((far) => far > 20);
      expect(behind.length).toBeGreaterThan(90);
      return mesh.count;
    });
    for (const count of drawn) expect(count).toBeGreaterThan(200);
    for (const count of drawn) expect(count).toBeLessThan(500);

    city.step(frameOf(company, { lens: lenses[0]! }));
    expect(mesh.count).toBe(230);
    const places = Array.from({ length: mesh.count }, (_, at) =>
      matrixAt(at).elements[12]!.toFixed(3),
    );
    const today = houses.slice(0, 230).map((house) => Math.fround(house.x).toFixed(3));
    expect(places.sort()).toEqual(today.sort());
    city.destroy();
  });

  it('city_and_ground_give_way_to_the_dots', () => {
    const shared = createShared();
    const city = createCity(shared);
    const ground = createGround(shared);
    const company = companyWith();
    for (const effect of [city, ground]) effect.step(frameOf(company));
    expect([city.object.visible, ground.object.visible]).toEqual([true, true]);
    const tones = (city.object as InstancedMesh<BoxGeometry, ShaderMaterial>).material.uniforms;
    expect(tones.uLit!.value).toBe(0.26);
    city.daylight(daylight(new Date(2026, 4, 12, 13)));
    expect(tones.uLit!.value).toBeCloseTo(0.1, 10);
    expect(tones.uSky!.value).toBeCloseTo(linear(0.075), 10);
    const sign = ground.object.children[1] as Mesh<BoxGeometry, MeshBasicMaterial>;
    shared.dots.value = 0.5;
    ground.step(frameOf(company));
    expect(sign.material.opacity).toBeCloseTo(0.065, 10);
    shared.dots.value = 1;
    for (const effect of [city, ground]) effect.step(frameOf(company));
    expect([city.object.visible, ground.object.visible]).toEqual([false, false]);
    let freed = false;
    (city.object as InstancedMesh).addEventListener('dispose', () => (freed = true));
    city.destroy();
    expect(freed).toBe(true);
    ground.destroy();
  });

  const everything = () => {
    const shared = createShared();
    shared.pixels.value = 700;
    const bag = new Mesh(new BoxGeometry(), new MeshBasicMaterial());
    const city = createCity(shared);
    city.daylight(daylight(new Date(2026, 4, 12, 13)));
    const streams = createStreams(shared);
    const effects = [
      city,
      createGround(shared),
      streams,
      createMemoryLights(shared, tips),
      createRacks(shared, leds),
      createBall(),
      createBag(bag),
    ];
    const company = companyWith(
      at('a', 'table-tennis-1'),
      at('b', 'table-tennis-2'),
      at('c', 'punching-bag'),
    );
    streams.send('a', 'b');
    for (const effect of effects) play(effect, company, 0, 0.5);
    return { effects, bag };
  };

  function stage() {
    renderer = new WebGLRenderer();
    renderer.setSize(320, 180);
    const failed: string[] = [];
    renderer.debug.onShaderError = (gl, program, vertex, fragment) => {
      failed.push(
        [
          gl.getProgramInfoLog(program),
          gl.getShaderInfoLog(vertex),
          gl.getShaderInfoLog(fragment),
        ].join('\n'),
      );
    };
    const camera = new PerspectiveCamera(26, 16 / 9, 0.3, 500);
    camera.position.set(45, 40, 70);
    camera.lookAt(17, 0, 15);
    return { renderer, camera, scene: new Scene(), failed };
  }

  it('every_effect_compiles', () => {
    const { renderer, camera, scene, failed } = stage();
    const { effects } = everything();
    for (const effect of effects) scene.add(effect.object);
    renderer.render(scene, camera);
    expect(failed).toEqual([]);
    expect(renderer.info.programs!.length).toBeGreaterThanOrEqual(6);
    effects.forEach((effect) => effect.destroy());
  });

  it('effects_free_what_they_made', () => {
    const { renderer, camera, scene } = stage();
    const { effects, bag } = everything();
    for (const effect of effects) scene.add(effect.object);
    renderer.render(scene, camera);
    effects.forEach((effect) => effect.destroy());
    // the bag belongs to the scene, so the test frees its own
    bag.removeFromParent();
    bag.geometry.dispose();
    bag.material.dispose();
    expect(renderer.info.memory.geometries).toBe(0);
    expect(renderer.info.memory.textures).toBe(0);
    expect(renderer.info.programs!.length).toBe(0);
    expect(scene.children).toEqual([]);
  });
});

describe('messages on the picture', () => {
  const width = 640;
  const height = 360;

  function afar() {
    renderer = new WebGLRenderer();
    renderer.setSize(width, height, false);
    const camera = overviewCamera();
    const shared = createShared();
    shared.pixels.value = height / (2 * Math.tan((13 * Math.PI) / 180));
    const streams = createStreams(shared);
    const scene = new Scene();
    scene.add(streams.object);
    const draw = () => {
      renderer!.render(scene, camera);
      const gl = renderer!.getContext();
      const pixels = new Uint8Array(width * height * 4);
      gl.readPixels(0, 0, width, height, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
      return pixels;
    };
    // rows count from the bottom, as the pixels do
    const on = (place: number[]) => {
      const point = new Vector3(place[0], place[1], place[2]).project(camera);
      return [((point.x + 1) / 2) * width, ((point.y + 1) / 2) * height] as const;
    };
    return { streams, draw, on };
  }

  const lit = (pixels: Uint8Array) =>
    pixels.filter((value, index) => index % 4 === 1 && value > 110).length;

  it('message_stream_is_seen_from_afar', () => {
    const { streams, draw } = afar();
    const company = companyWith(figureAt('a', 2, 2), figureAt('b', 30, 20));
    streams.send('a', 'b');
    play(streams, company, 0, 1.2);
    // three times what the faint streams lit
    expect(lit(draw())).toBeGreaterThan(210);
    streams.destroy();
  });

  it('many_streams_never_turn_pure_white', () => {
    const { streams, draw } = afar();
    const company = companyWith(figureAt('a', 2, 2), figureAt('b', 30, 20));
    for (let message = 0; message < 6; message += 1) streams.send('a', 'b');
    play(streams, company, 0, 1.2);
    const pixels = draw();
    const most = [0, 1, 2].map((channel) =>
      pixels.reduce((top, value, index) => (index % 4 === channel ? Math.max(top, value) : top), 0),
    );
    expect(most[0]).toBeLessThanOrEqual(250);
    expect(most[1]).toBeLessThanOrEqual(250);
    expect(most[2]).toBeLessThanOrEqual(251);
    streams.destroy();
  });

  it('streams_swell_in_and_out_without_a_pop', () => {
    const { streams, draw } = afar();
    const from = figureAt('a', 2, 2);
    const to = figureAt('b', 30, 20);
    const company = companyWith(from, to);
    const seconds = pace.streamFlight + Math.hypot(28, 18) * pace.streamPerMetre;
    streams.send('a', 'b');
    let time = play(streams, company, 0, 2 * step);
    expect(lit(draw())).toBe(0);
    time = play(streams, company, time, 1.2);
    expect(lit(draw())).toBeGreaterThan(100);
    // only the last points are still under way
    play(streams, company, time, step + pace.streamLength + seconds * 0.985);
    const ring = (streams.object as Points).children[0]!;
    ring.visible = false;
    expect(lit(draw())).toBe(0);
    streams.destroy();
  });

  // a ring alone, seen by a camera at a distance from a head
  function ringAt(distance: number) {
    renderer = new WebGLRenderer();
    renderer.setSize(width, height, false);
    const camera = new PerspectiveCamera(26, width / height, 0.3, 500);
    camera.position.set(0, 1.6, distance);
    camera.lookAt(0, 1.6, 0);
    const uniforms = {
      uClock: { value: 0 },
      uPixels: { value: height / (2 * Math.tan((13 * Math.PI) / 180)) },
      uRatio: { value: 1 },
      uShown: { value: 1 },
    };
    const bursts = createBursts(uniforms, 1);
    const spot = new Vector3(0, 1.6, 0);
    bursts.add(0, spot, 0);
    const scene = new Scene();
    scene.add(bursts.object);
    const at = (age: number) => {
      uniforms.uClock.value = age * pace.streamLength;
      bursts.follow();
      renderer!.render(scene, camera);
      const gl = renderer!.getContext();
      const pixels = new Uint8Array(width * height * 4);
      gl.readPixels(0, 0, width, height, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
      return Array.from({ length: width * height }, (_, index) => [
        ...pixels.subarray(index * 4, index * 4 + 3),
      ]);
    };
    const pixelsPerMetre = uniforms.uPixels.value / distance;
    return { at, spot, uniforms, pixelsPerMetre };
  }

  const most = (picture: number[][]) =>
    picture.reduce((top, [, green]) => Math.max(top, green!), 0);
  const column = (picture: number[][]) => {
    const on = picture.flatMap(([, green], index) => (green! > 60 ? [index % width] : []));
    return on.reduce((sum, value) => sum + value, 0) / on.length;
  };
  // 0.12 is where the ring is at full strength
  const ages = [0, 0.05, 0.12, 0.15, 0.3, 0.5, 0.7, 0.9];

  it('ring_swells_softly_from_nothing', () => {
    const { at } = ringAt(20);
    expect(most(at(0))).toBe(0);
    expect(most(at(0.02))).toBeLessThan(60);
    expect(most(at(0.3))).toBeGreaterThan(150);
  });

  it('ring_never_turns_pure_white', () => {
    const { at } = ringAt(3);
    for (const age of ages) expect(most(at(age))).toBeLessThanOrEqual(250);
  });

  it('ring_goes_with_the_switch', () => {
    const { at, uniforms } = ringAt(20);
    uniforms.uShown.value = 0;
    expect(most(at(0.3))).toBe(0);
  });

  it('ring_walks_on_with_the_receiver', () => {
    const { at, spot, pixelsPerMetre } = ringAt(20);
    const before = column(at(0.3));
    spot.x += 2;
    expect(column(at(0.3)) - before).toBeGreaterThan(1.5 * pixelsPerMetre);
  });

  it.each([2, 4, 7.2])('ring_leaves_the_face_free_%s_metres_away', (distance) => {
    const { at, pixelsPerMetre } = ringAt(distance);
    // half a head
    const face = 0.14 * pixelsPerMetre;
    for (const age of ages) {
      const covered = at(age).filter(
        ([, green], index) =>
          green! > 12 &&
          Math.hypot((index % width) - width / 2, Math.floor(index / width) - height / 2) < face,
      );
      expect(covered).toHaveLength(0);
    }
  });

  it('arrival_bursts_at_the_receiver_and_goes_again', () => {
    const { streams, draw, on } = afar();
    const receiver = figureAt('b', 17, 15);
    const company = companyWith(figureAt('a', 4, 15), receiver);
    streams.send('a', 'b');
    let arrived = 0;
    let time = 0;
    while (!arrived) {
      time += step;
      streams.step(frameOf(company, { time, seconds: step }));
      if (streams.landed().includes('b')) arrived = time;
    }
    const [x, y] = on(headOf(receiver));
    // below the head, where no stream comes from
    const below = () => {
      const pixels = draw();
      let count = 0;
      for (let row = Math.round(y) - 30; row < y - 9; row += 1)
        for (let column = Math.round(x) - 30; column < x + 30; column += 1)
          if (pixels[(row * width + column) * 4 + 1]! > 60) count += 1;
      return count;
    };
    time = play(streams, company, time, arrived + 0.25);
    expect(below()).toBeGreaterThan(20);
    play(streams, company, time, arrived + pace.streamLength + 0.1);
    expect(below()).toBe(0);
    streams.destroy();
  });
});
