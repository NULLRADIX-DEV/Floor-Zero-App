import type { OfficeKey } from '../office/office';

export type StagePhase = 'plan' | 'loading' | 'ready' | 'failed'; // plan: no office is asked for

export const officeLost = 'Das Büro lässt sich hier nicht zeichnen. Alles andere geht wie gewohnt.';

class StageStatus {
  phase = $state<StagePhase>('plan');
  officeKeys = $state.raw<readonly OfficeKey[]>([]); // empty unless ready
  told = $state(false); // the sentence about a failed office was closed

  get hasControls(): boolean {
    return this.phase === 'loading' || this.phase === 'ready';
  }
}

export const stageStatus = new StageStatus();
