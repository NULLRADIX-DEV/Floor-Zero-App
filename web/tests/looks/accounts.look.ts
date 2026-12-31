import { test } from 'vitest';
import type { AccountView } from '../../src/api/types.gen';
import { sampleCompany } from '../../src/sample/company';
import { brokenSource } from '../../src/sample/sampleSource';
import { panel } from '../../src/views/accounts';
import { changedSource } from '../support/company';
import { picture, preparePictures, silentSource, sizes } from '../support/viewLooks';

const first: AccountView = sampleCompany().sections.accounts[0]!;
const freeAt = first.windows[0]!.resetsAt;

const states = {
  usual: () => changedSource(),
  troubled: () =>
    changedSource({
      accounts: [
        { ...first, stage: 'full', warns: true, freeAt, forecast: 'Reicht noch etwa 1 Stunde.' },
      ],
    }),
  signedOut: () => changedSource({ accounts: [{ ...first, stage: 'signInNeeded', windows: [] }] }),
  empty: () => changedSource({ accounts: [] }),
  loading: () => silentSource,
  broken: () => brokenSource(),
};

preparePictures();

for (const size of sizes)
  test.for(Object.keys(states) as (keyof typeof states)[])(
    `accounts_look_the_same ${size[0]} %s`,
    async (state) => {
      await picture(panel, states[state](), size, `accounts-${state}`);
    },
  );
