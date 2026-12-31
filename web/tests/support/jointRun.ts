import type { Blend } from '../../src/office/figure/blend';
import { poseSize } from '../../src/office/figure/pose';

// steps a blend like a running office and keeps the largest jump of a joint speed, in rad/s
export function jointRun(blend: Blend, start: number, rate = 60) {
  blend.settle(start);
  const before = Float32Array.from(blend.pose);
  const speeds = new Float64Array(poseSize);
  let frame = 0;
  const run = {
    blend,
    jump: 0,
    steps(count: number): void {
      for (let index = 0; index < count; index += 1) {
        frame += 1;
        blend.step(start + frame / rate, 1 / rate);
        blend.pose.forEach((value, joint) => {
          const speed = (value - before[joint]!) * rate;
          if (frame > 1) run.jump = Math.max(run.jump, Math.abs(speed - speeds[joint]!));
          speeds[joint] = speed;
        });
        before.set(blend.pose);
      }
    },
  };
  return run;
}
