import type { MomentView } from '../../api/types.gen';
import { ceoId, type OfficeMoment } from '../state';

export function officeMomentOf({ kind, personId, toPersonId }: MomentView): OfficeMoment {
  if (kind === 'message') return { kind, from: personId, to: toPersonId ?? ceoId };
  return { kind: 'result', person: personId, good: kind === 'passed' };
}
