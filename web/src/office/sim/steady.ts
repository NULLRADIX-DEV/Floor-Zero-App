import { pace } from '../../motion/pace';
import { searchGoal, type Goal } from './goal';

interface Waiting {
  goal: Goal;
  seconds: number;
}

const samePlace = (a: Goal, b: Goal) =>
  a.where === b.where && (a.where !== 'behind' || a.partner === b.partner);

const samePose = (a: Goal, b: Goal) => a.pose === b.pose && a.partner === b.partner;

const isWork = (goal: Goal) => goal.where !== 'pause' && goal.where !== 'stay';

export class Steady {
  private held: Goal;
  private pose: Waiting;
  private place: Waiting | null = null;
  private resting: boolean; // in the pause, or in a talk that began there
  private searched: number | null;
  private away = 0;

  constructor(first: Goal) {
    this.held = first;
    this.pose = { goal: first, seconds: 0 };
    this.resting = first.where === 'pause';
    this.searched = first.searching ?? null;
  }

  take(goal: Goal, seconds: number): Goal {
    const next = this.withSearchSoFar(goal, seconds);
    if (next.urgent || (this.resting && isWork(next))) return this.hold(next);

    this.pose.seconds += seconds;
    if (samePlace(next, this.held)) {
      this.place = null;
      if (!samePose(next, this.pose.goal)) this.pose = { goal: next, seconds: 0 };
    } else if (this.place && samePlace(next, this.place.goal)) {
      this.place = { goal: next, seconds: this.place.seconds + seconds };
    } else {
      this.place = { goal: next, seconds: 0 };
    }

    if (this.place && this.place.seconds >= pace.steadyPlace) return this.hold(this.place.goal);
    if (this.pose.seconds >= pace.steadyPose) this.held = this.pose.goal;
    return this.held;
  }

  private hold(goal: Goal): Goal {
    this.resting = goal.where === 'pause' || (goal.where === 'stay' && this.resting);
    this.held = goal;
    this.pose = { goal, seconds: 0 };
    this.place = null;
    return goal;
  }

  // a search keeps its start over breaks shorter than a change of place
  private withSearchSoFar(goal: Goal, seconds: number): Goal {
    if (this.searched !== null) this.searched += seconds;
    if (goal.searching === undefined) {
      this.away += seconds;
      if (this.away >= pace.steadyPlace) this.searched = null;
      return goal;
    }
    this.away = 0;
    this.searched = Math.max(this.searched ?? 0, goal.searching);
    return searchGoal(this.searched);
  }
}
