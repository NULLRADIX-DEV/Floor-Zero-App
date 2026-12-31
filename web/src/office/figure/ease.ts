import { glide } from '../../motion/timing';

// 0 before from, 1 after to, soft in between
export function ease(from: number, to: number, value: number): number {
  return glide(Math.min(1, Math.max(0, (value - from) / (to - from))));
}
