import type { LiveSource } from '../../src/api/source';
import type { LiveBatch, LiveChange } from '../../src/api/types.gen';
import type { Company } from '../../src/sample/company';
import { sampleSource } from '../../src/sample/sampleSource';

// The sample company as a running host, push sends a later change
export function pushingSample(company?: Company) {
  const sample = sampleSource(company);
  let deliver: (batch: LiveBatch) => void = () => {};
  let seq = 0;
  const source: LiveSource = {
    call: sample.call,
    // without a known epoch every test starts anew
    follow(_epoch, _after, onBatch, onEnd) {
      // the sample sends on its own too, both share one count
      deliver = (batch) => onBatch({ ...batch, seq: ++seq });
      return sample.follow(null, 0, (batch) => deliver(batch), onEnd);
    },
  };
  const push = (...changes: LiveChange[]) =>
    deliver({ epoch: 'sample', seq, fresh: false, changes });
  return { source, push };
}
