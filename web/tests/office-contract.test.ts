import { expectTypeOf, test } from 'vitest';
import type { FigureLook as HostLook } from '../src/api/types.gen';
import type { FigureLook } from '../src/office/state';

test('Look_words_fit_the_office', () => {
  expectTypeOf<HostLook>().toExtend<FigureLook>();
  expectTypeOf<FigureLook>().toExtend<HostLook>();
});
