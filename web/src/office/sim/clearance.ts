import { shoe } from '../figure/legs';
import type { Stand } from './guide';
import { bulge } from './swing';

const { sin, cos, min, max, hypot } = Math;

const gap = 0.105; // metres between the middle lines of two shoes that pass
const least = 0.09; // metres that are kept however a foot is led
const soft = 0.008; // metres over which it starts to give way
const middle = (shoe.toe + shoe.heel) / 2;
const looks = 8; // moments of a step that are looked at

// metres from a point to the middle line of a shoe that stands at 0 and looks along z
const beside = (x: number, z: number): number => hypot(x, z - min(shoe.toe, max(shoe.heel, z)));

// metres between the middle lines of a shoe there and of the one that stands at 0
function between(x: number, z: number, yaw: number): number {
  const [turnX, turnZ] = [sin(yaw), cos(yaw)];
  const heelX = x + shoe.heel * turnX;
  const toeX = x + shoe.toe * turnX;
  if (heelX * toeX < 0) {
    const cut = z + (shoe.heel - (heelX * (shoe.toe - shoe.heel)) / (toeX - heelX)) * turnZ;
    if (cut > shoe.heel && cut < shoe.toe) return 0;
  }
  // an end of the standing shoe, seen from the other one
  const from = (end: number) =>
    beside(-x * turnZ - (end - z) * turnX, (end - z) * turnZ - x * turnX);
  return min(
    beside(heelX, z + shoe.heel * turnZ),
    beside(toeX, z + shoe.toe * turnZ),
    from(shoe.heel),
    from(shoe.toe),
  );
}

// keeps a stepping foot clear of the shoe beside it
export class Clearance {
  private readonly on: Stand = { x: 0, z: 0, yaw: 0 };
  private standing: Stand = { x: 0, z: 0, yaw: 0 };
  private sin = 0;
  private cos = 1;

  constructor(private readonly scale: number) {}

  // the shoe that is in the way
  of(standing: Stand): void {
    this.standing = standing;
    this.sin = sin(standing.yaw);
    this.cos = cos(standing.yaw);
  }

  // metres a shoe there has to go towards x and z until the two are that far apart
  outside(at: Stand, x: number, z: number, wanted = gap): number {
    let out = 0;
    for (let again = 0; again < 8; again += 1) {
      const lack = wanted - this.apart(at, x * out, z * out);
      if (lack < 0.002) break;
      out += lack * this.scale;
    }
    return out;
  }

  // metres the straight way has to swing out in its middle, to its left or to its right
  detour(from: Stand, to: Stand, side: 1 | -1): number {
    const { on } = this;
    const [x, z, turn] = [to.x - from.x, to.z - from.z, to.yaw - from.yaw];
    const way = hypot(x, z) || 1;
    const first = this.apart(from);
    const last = this.apart(to);
    let most = 0;
    for (let look = 1; look < looks; look += 1) {
      const part = look / looks;
      const wanted = min(gap, first + 3 * gap * part, last + 3 * gap * (1 - part));
      on.x = from.x + x * part;
      on.z = from.z + z * part;
      on.yaw = from.yaw + turn * part;
      const out = this.outside(on, (side * z) / way, (-side * x) / way, wanted);
      most = max(most, out / bulge(part));
    }
    return most;
  }

  // moves a foot in the air softly away from the standing one before it gets into it
  keep(at: Stand, over: number): void {
    const { standing } = this;
    const near = this.apart(at);
    const free = Math.sqrt(max(0, least ** 2 - (over / this.scale) ** 2));
    if (free === 0 || near > free + 6 * soft) return;
    const ahead = middle * this.scale;
    const x = at.x - standing.x + ahead * (sin(at.yaw) - this.sin);
    const z = at.z - standing.z + ahead * (cos(at.yaw) - this.cos);
    const far = hypot(x, z) || 1;
    const wanted = near + soft * Math.log(1 + Math.exp((free - near) / soft));
    const out = this.outside(at, x / far, z / far, wanted);
    at.x += (x / far) * out;
    at.z += (z / far) * out;
  }

  // in the size of the figure, for a shoe moved by that much
  private apart(at: Stand, movedX = 0, movedZ = 0): number {
    const x = (at.x + movedX - this.standing.x) / this.scale;
    const z = (at.z + movedZ - this.standing.z) / this.scale;
    return between(
      x * this.cos - z * this.sin,
      x * this.sin + z * this.cos,
      at.yaw - this.standing.yaw,
    );
  }
}
