import type { PlanStage } from '../../api/types.gen';

export const stageWords: Record<PlanStage, string> = {
  waitsForYou: 'Wartet auf dich',
  returned: 'Zurückgegeben',
  approved: 'In Arbeit',
  finished: 'Fertig',
  replaced: 'Ersetzt',
};
