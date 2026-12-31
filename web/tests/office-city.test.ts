import { PerspectiveCamera } from 'three';
import { describe, expect, it } from 'vitest';
import { aim } from '../src/office/camera/projection';
import { spreads } from '../src/office/camera/shots';
import { floorSize } from '../src/office/floor/rooms';
import { houses, type House } from '../src/office/scene/effects/cityHouses';
import { presenceFrom } from '../src/office/scene/effects/citySight';
import type { Lens } from '../src/office/views/view';

const today = 230;
const degrees = Math.PI / 180;
const street = -46;
// the floor with its glass and the lettering in front of it
const office = { left: 0, right: floorSize.width, back: 0, front: floorSize.depth + 6.5 };
const heights = [-0.35, 0, 1.5, 3.2];

const lensOf = (over: Partial<Lens> = {}): Lens => ({
  x: 17.4,
  y: 0,
  z: 16.6,
  distance: 80,
  azimuth: 0.62,
  polar: 0.92,
  spread: spreads.solid,
  ...over,
});

const presence = (house: House, lens: Lens) => presenceFrom(lens)(house);

const turns = (step: number) => Array.from({ length: 360 / step }, (_, at) => at * step * degrees);

function eyeOf(lens: Lens): number[] {
  const camera = new PerspectiveCamera();
  aim(camera, lens, { width: 1440, height: 900 }, { x: 0, y: 0 });
  return camera.position.toArray();
}

const officePoints: number[][] = [];
for (let x = office.left; x <= office.right; x += 2)
  for (let z = office.back; z <= office.front; z += 1.825)
    for (const y of heights) officePoints.push([x, y, z]);

// whether the straight line between two points passes through the house
function crosses(house: House, from: number[], to: number[]): boolean {
  const low = [house.x - house.width / 2, street, house.z - house.depth / 2];
  const high = [house.x + house.width / 2, house.top, house.z + house.depth / 2];
  let near = 0;
  let far = 1;
  for (let side = 0; side < 3; side += 1) {
    const way = to[side]! - from[side]!;
    if (way === 0) {
      if (from[side]! < low[side]! || from[side]! > high[side]!) return false;
      continue;
    }
    const a = (low[side]! - from[side]!) / way;
    const b = (high[side]! - from[side]!) / way;
    near = Math.max(near, Math.min(a, b));
    far = Math.min(far, Math.max(a, b));
    if (near > far) return false;
  }
  return true;
}

describe('office city', () => {
  it('the_houses_of_the_usual_picture_stay_where_they_were', () => {
    const before = houses.slice(0, today);
    const sum = before.reduce((all, h) => all + h.x + h.z + h.width + h.depth + h.top, 0);
    expect(sum).toBeCloseTo(-8684.542206435515, 8);
    expect(before[0]!.x).toBeCloseTo(-16.962299173690692, 10);
    expect(before[today - 1]!.z).toBeCloseTo(-78.28486246479854, 10);
  });

  it('houses_stand_on_every_side', () => {
    const beyond = [
      (h: House) => h.z + h.depth / 2 < 0,
      (h: House) => h.x + h.width / 2 < 0,
      (h: House) => h.z - h.depth / 2 > office.front,
      (h: House) => h.x - h.width / 2 > office.right,
    ];
    for (const side of beyond) expect(houses.filter(side).length).toBeGreaterThan(90);
  });

  it('the_usual_angle_shows_the_houses_of_today_and_no_others', () => {
    const rooms = { azimuth: 0.5, polar: 0.95, x: 3.5, y: 0.5, z: 3.5 };
    for (const lens of [lensOf(), lensOf(rooms), lensOf({ azimuth: 0.62, polar: 1.1 })])
      for (const distance of [12, 40, 80, 150, 240]) {
        const shown = houses.map(presenceFrom({ ...lens, distance }));
        expect(shown.slice(0, today).filter((value) => value !== 1)).toEqual([]);
        expect(shown.slice(today).filter((value) => value !== 0)).toEqual([]);
      }
  });

  it('no_house_stands_between_the_camera_and_the_office', () => {
    const targets = [
      { x: 17.4, y: 0, z: 16.6 },
      { x: 0, y: 1, z: 0 },
      { x: 34, y: 1, z: 30 },
      { x: 0, y: 1, z: 30 },
      { x: 34, y: 1, z: 0 },
    ];
    const blocked: string[] = [];
    for (const target of targets)
      for (const azimuth of turns(15))
        for (const polar of [0.12, 0.92, 1.22, 1.42])
          for (const distance of [6, 20, 45, 80, 200]) {
            const lens = lensOf({ ...target, azimuth, polar, distance });
            const eye = eyeOf(lens);
            const presence = presenceFrom(lens);
            for (const house of houses) {
              if (house.top < -0.35 || presence(house) === 0) continue;
              if (officePoints.some((point) => crosses(house, eye, point)))
                blocked.push(`${azimuth.toFixed(2)} ${polar} ${distance} ${house.x} ${house.z}`);
            }
          }
    expect(blocked.slice(0, 5)).toEqual([]);
  }, 120_000);

  it('nothing_pops_in_while_the_office_turns', () => {
    let largest = 0;
    for (const polar of [0.92, 1.42])
      for (const distance of [8, 80, 200]) {
        let last: number[] | null = null;
        for (let angle = 0; angle <= 360; angle += 0.5) {
          const lens = lensOf({ azimuth: angle * degrees, polar, distance });
          const now = houses.map(presenceFrom(lens));
          if (last) now.forEach((v, at) => (largest = Math.max(largest, Math.abs(v - last![at]!))));
          last = now;
        }
      }
    // even zoomed all the way out a house takes some degrees of turning to come or go
    expect(largest).toBeLessThan(0.18);
  }, 60_000);

  it('a_city_stands_behind_the_office_from_every_side', () => {
    for (const azimuth of turns(5)) {
      const lens = lensOf({ azimuth });
      const behind = houses.filter(
        (h) =>
          (lens.x - h.x) * Math.sin(azimuth) + (lens.z - h.z) * Math.cos(azimuth) > 20 &&
          presence(h, lens) > 0.9,
      );
      expect(behind.length).toBeGreaterThan(90);
    }
  });

  it('only_a_part_of_the_houses_is_ever_drawn', () => {
    for (const azimuth of turns(5)) {
      const drawn = houses.filter((house) => presence(house, lensOf({ azimuth })) > 0);
      expect(drawn.length).toBeLessThan(500);
    }
  });
});
