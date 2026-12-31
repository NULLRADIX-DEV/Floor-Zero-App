import { describe, expect, it } from 'vitest';
import { daylight, type Daylight } from '../src/office/scene/effects/daylight';

const at = (hour: number, minute = 0) => new Date(2026, 4, 12, hour, minute);

const night: Daylight = { moon: 0.95, tilt: 0, fill: 0.5, sky: 0.047, windows: 0.26 };
const noon: Daylight = { moon: 1.25, tilt: 0.5, fill: 0.62, sky: 0.075, windows: 0.1 };

describe('daylight', () => {
  it('night_is_the_approved_look', () => {
    for (const [hour, minute] of [
      [20, 0],
      [22, 0],
      [0, 0],
      [3, 30],
      [6, 0],
    ] as const)
      expect(daylight(at(hour, minute))).toEqual(night);
    for (const key of Object.keys(noon) as (keyof Daylight)[])
      expect(daylight(at(13))[key]).toBeCloseTo(noon[key], 10);
  });

  it('day_starts_at_six', () => {
    expect(daylight(at(6, 10)).moon).toBeGreaterThan(night.moon);
    expect(daylight(at(19, 50)).moon).toBeGreaterThan(night.moon);
  });

  it('day_has_no_step', () => {
    const minutes = Array.from({ length: 24 * 60 + 1 }, (_, minute) => daylight(at(0, minute)));
    for (const key of Object.keys(noon) as (keyof Daylight)[]) {
      const span = Math.abs(noon[key] - night[key]);
      const low = Math.min(noon[key], night[key]);
      minutes.forEach((now, index) => {
        expect(now[key]).toBeGreaterThanOrEqual(low - 1e-9);
        expect(now[key]).toBeLessThanOrEqual(low + span + 1e-9);
        if (index) expect(Math.abs(now[key] - minutes[index - 1]![key])).toBeLessThan(span / 200);
        // the slope changes gently, also where the day starts, peaks and ends
        if (index > 1)
          expect(
            Math.abs(now[key] - 2 * minutes[index - 1]![key] + minutes[index - 2]![key]),
          ).toBeLessThan(span * 3.5e-5);
      });
    }
  });
});
