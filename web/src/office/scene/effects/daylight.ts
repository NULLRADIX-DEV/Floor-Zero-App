import { ease } from '../../figure/ease';

export interface Daylight {
  moon: number;
  tilt: number; // how far the moon climbs
  fill: number;
  sky: number; // tone behind everything
  windows: number; // share of lit windows in the city
}

export const night: Daylight = { moon: 0.95, tilt: 0, fill: 0.5, sky: 0.047, windows: 0.26 };
const noon: Daylight = { moon: 1.25, tilt: 0.5, fill: 0.62, sky: 0.075, windows: 0.1 };
const hours = { dawn: 6, noon: 13, dusk: 20 };

export function daylight(at: Date): Daylight {
  const hour = at.getHours() + at.getMinutes() / 60 + at.getSeconds() / 3600;
  const day = ease(hours.dawn, hours.noon, hour) * (1 - ease(hours.noon, hours.dusk, hour));
  const mix = (key: keyof Daylight) => night[key] + (noon[key] - night[key]) * day;
  return {
    moon: mix('moon'),
    tilt: mix('tilt'),
    fill: mix('fill'),
    sky: mix('sky'),
    windows: mix('windows'),
  };
}
