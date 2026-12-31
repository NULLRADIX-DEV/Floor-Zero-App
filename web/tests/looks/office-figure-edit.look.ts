import { expect, test } from 'vitest';
import { page } from 'vitest/browser';
import { CallProblem } from '../../src/api/call';
import { live } from '../../src/api/live.svelte';
import { ceoId } from '../../src/office/state';
import { sampleCompany } from '../../src/sample/company';
import { panel } from '../../src/views/figure';
import { changeFigure, changing } from '../../src/views/figure/draft.svelte';
import { calm } from '../support/frames';
import { pushingSample } from '../support/pushing';
import { picture, preparePictures, sizes } from '../support/viewLooks';

preparePictures();

const kai = '00000000-0000-4000-8001-000000000003';
const shot = async (name: string) => {
  await calm();
  await expect.element(page.elementLocator(document.body)).toMatchScreenshot(name);
};

test.for(sizes)('figure_looks_the_same %s', async ([width, height]) => {
  const company = sampleCompany();
  company.calls['figures.save'] = () => {
    throw new CallProblem('failed');
  };
  const { source, push } = pushingSample(company);
  changing.id = ceoId;
  await picture(panel, source, [width, height], 'ceo');

  changeFigure(kai);
  await expect.poll(() => live.section('people').size).toBeGreaterThan(0);
  await shot(`person-${width}`);

  await page.getByRole('radio', { name: 'Glatze' }).click();
  await page.getByRole('button', { name: 'Speichern' }).click();
  push({
    name: 'figures',
    items: [{ id: kai, partnerId: null, look: elsewhere }],
    removed: [],
  });
  await shot(`trouble-${width}`);
});

const elsewhere = {
  hair: 'bun',
  hairTone: 0.5,
  skin: 0.6,
  cloth: 0.5,
  width: 1,
  top: 'blazer',
  extra: 'none',
} as const;
