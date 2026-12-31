import { pace } from '../../motion/pace';
import type { PoseId } from '../figure/poseId';
import type { OfficePerson } from '../state';

export type Where = 'desk' | 'archive' | 'planning' | 'behind' | 'pause' | 'stay';

export interface Goal {
  where: Where;
  pose: PoseId | null; // null: the pose of the spot
  partner: string | null;
  urgent: boolean;
  searching?: number; // seconds, so Steady can bridge short breaks
}

const to = (where: Where, pose: PoseId | null = null, partner: string | null = null): Goal => ({
  where,
  pose,
  partner,
  urgent: false,
});

export const searchGoal = (seconds: number): Goal => ({
  ...(seconds < pace.longSearch ? to('desk', 'read') : to('archive')),
  searching: seconds,
});

// now: epoch milliseconds
export function goalOf(person: OfficePerson, now: number): Goal {
  const seconds = (now - person.since) / 1000;
  if (person.hand) return { ...to('desk', 'hand'), urgent: true };
  switch (person.activity) {
    case 'writing':
      return to('desk', 'type');
    case 'running':
      return to('desk', 'read');
    case 'searching':
      return searchGoal(seconds);
    case 'thinking':
      return to('desk', seconds < pace.longThought ? 'think' : 'lean');
    case 'planning':
      return to('planning');
    case 'reviewing':
      return person.partner === null ? to('desk', 'read') : to('behind', null, person.partner);
    case 'talking':
      return to('stay', 'talk', person.partner);
    case 'waiting':
      return to('desk', 'rest');
    case 'free':
      return to('pause');
  }
}
