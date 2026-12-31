import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';

interface Hand {
  target: number;
  last: number;
  trail: Stretch[]; // the frames of the last moment, oldest first
  lag: Spring; // what is left of the speed it had when taken
}

interface Stretch {
  way: number;
  seconds: number;
}

// one value of the camera: on a spring to its goal, or in the hand of the user
export class Axis implements Spring {
  value = 0;
  speed = 0;
  goal = 0;
  private hand: Hand | null = null;

  get held(): number {
    return this.hand?.target ?? this.value;
  }

  get taken(): boolean {
    return this.hand !== null;
  }

  // drift: the speed the target itself takes on at once
  hold(target: number, drift = 0): void {
    this.hand ??= {
      target: this.value,
      last: this.value,
      trail: [],
      lag: { value: 0, speed: this.speed - drift },
    };
    this.hand.target = target;
  }

  step(seconds: number): void {
    const hand = this.hand;
    if (!hand) return pull(this, this.goal, pace.cameraRate, seconds);
    pull(hand.lag, 0, pace.cameraRate, seconds);
    this.value = hand.target + hand.lag.value;
    this.speed = rateOf(hand, seconds) + hand.lag.speed;
  }

  settle(): void {
    settle(this, this.hand?.target ?? this.goal);
    if (this.hand) this.hand = { target: this.value, last: this.value, trail: [], lag: still() };
  }

  // lets go: the goal is where the present speed would come to rest
  glide(min = -Infinity, max = Infinity): void {
    this.hand = null;
    this.goal = Math.min(max, Math.max(min, this.value + this.speed / pace.cameraRate));
  }

  scale(pivot: number, factor: number): void {
    this.value += (this.value - pivot) * (factor - 1);
    this.goal += (this.goal - pivot) * (factor - 1);
  }
}

// a finger reports at its own pace, so one frame alone says little about its speed
function rateOf(hand: Hand, seconds: number): number {
  const { trail } = hand;
  if (seconds > 0) {
    trail.push({ way: hand.target - hand.last, seconds });
    hand.last = hand.target;
  }
  let way = 0;
  let time = 0;
  let from = trail.length;
  while (from > 0 && time < pace.longestStep) {
    from -= 1;
    way += trail[from]!.way;
    time += trail[from]!.seconds;
  }
  trail.splice(0, from);
  return time > 0 ? way / time : 0;
}

const still = (): Spring => ({ value: 0, speed: 0 });
