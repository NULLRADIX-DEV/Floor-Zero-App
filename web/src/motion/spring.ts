export interface Spring {
  value: number;
  speed: number;
}

// critically damped, exact for any step
export function pull(spring: Spring, goal: number, rate: number, seconds: number): void {
  const offset = spring.value - goal;
  const drift = spring.speed + rate * offset;
  const decay = Math.exp(-rate * seconds);
  spring.value += offset * (decay - 1) + drift * seconds * decay;
  spring.speed = (spring.speed - rate * drift * seconds) * decay;
}

export function pullAngle(spring: Spring, goal: number, rate: number, seconds: number): void {
  const turn = 2 * Math.PI;
  const way = goal - spring.value;
  pull(spring, goal - turn * Math.round(way / turn), rate, seconds);
}

export function settle(spring: Spring, goal: number): void {
  spring.value = goal;
  spring.speed = 0;
}
