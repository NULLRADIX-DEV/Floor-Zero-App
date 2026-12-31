import { test } from 'vitest';
import { sampleCompany } from '../../src/sample/company';
import { brokenSource } from '../../src/sample/sampleSource';
import { panel } from '../../src/views/memory';
import { changedSource } from '../support/company';
import { picture, preparePictures, silentSource, sizes } from '../support/viewLooks';

const { branches } = sampleCompany().calls['memory.search']({ words: '', branch: null });

const states = {
  usual: () => changedSource(),
  empty: () => changedSource({}, { 'memory.search': () => ({ branches, entries: [] }) }),
  loading: () => silentSource,
  broken: () => brokenSource(),
};

preparePictures();

for (const size of sizes)
  test.for(Object.keys(states) as (keyof typeof states)[])(
    `memory_looks_the_same ${size[0]} %s`,
    async (state) => {
      await picture(panel, states[state](), size, `memory-${state}`);
    },
  );
