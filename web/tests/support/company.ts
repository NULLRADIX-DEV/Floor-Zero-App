import type { LiveSource } from '../../src/api/source';
import { sampleCompany, type Company } from '../../src/sample/company';
import { sampleSource } from '../../src/sample/sampleSource';

export function changedSource(
  sections: Partial<Company['sections']> = {},
  calls: Partial<Company['calls']> = {},
): LiveSource {
  const company = sampleCompany();
  const source = sampleSource({
    sections: { ...company.sections, ...sections },
    flows: company.flows,
    calls: { ...company.calls, ...calls },
  });
  return {
    // an earlier test must not be continued, its state would stay
    follow: (_epoch, _after, onBatch, onEnd) => source.follow(null, 0, onBatch, onEnd),
    call: source.call,
  };
}
