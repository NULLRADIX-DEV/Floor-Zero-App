import { expect, test } from 'vitest';
import { clock, emptyCompany, sampleCompany } from '../src/sample/company';
import { officeMoments } from '../src/sample/office';

test('sample_office_is_filled', () => {
  const { sections, flows } = sampleCompany();
  const idOf = (name: string) => sections.people.find((person) => person.name === name)!.id;

  expect(sections.office).toEqual([{ id: 'office', style: 'solid', messages: true, volume: 0.5 }]);
  expect(sections.figures).toEqual([
    { id: idOf('Mira Stein'), partnerId: idOf('Jonas Weidt'), look: null },
    { id: idOf('Paul Ebner'), partnerId: idOf('Jonas Weidt'), look: null },
  ]);
  const partnered = sections.figures
    .filter((figure) => figure.partnerId)
    .map((figure) => figure.id);
  const reviewing = sections.people.filter((person) => person.activity === 'reviewing');
  expect(reviewing.length).toBeGreaterThan(0);
  expect(partnered).toEqual(expect.arrayContaining(reviewing.map((person) => person.id)));
  expect(emptyCompany().sections.office).toEqual(sections.office);
  expect(emptyCompany().flows.moments).toEqual([]);
  expect(new Set(flows.moments.map((moment) => moment.kind))).toEqual(
    new Set(['message', 'passed', 'failed']),
  );
  expect(new Set(flows.moments.map((moment) => moment.id)).size).toBe(flows.moments.length);
  expect(flows.moments).toEqual(officeMoments(sections.people, clock));
});

test('sample_moments_follow_the_clock', () => {
  const later = '2030-05-01T08:00:00.000Z';
  const times = officeMoments(sampleCompany().sections.people, later).map((m) => Date.parse(m.at));

  expect(times[0]).toBe(Date.parse(later));
  for (const [index, time] of times.slice(1).entries()) {
    expect(time - times[index]!).toBeGreaterThanOrEqual(2000);
    expect(time - times[index]!).toBeLessThanOrEqual(10_000);
  }
});

test('sample_moments_only_name_known_people', () => {
  const { sections, flows } = sampleCompany();
  const known = sections.people.map((person) => person.id);
  const named = flows.moments.flatMap((moment) =>
    [moment.personId, moment.toPersonId ?? []].flat(),
  );

  expect(known).toEqual(expect.arrayContaining(named));
  expect(new Set(named)).toEqual(new Set(known));
  for (const { kind, personId, toPersonId } of flows.moments) {
    if (kind !== 'message') expect(toPersonId).toBeNull();
    else {
      expect(toPersonId).not.toBeNull();
      expect(toPersonId).not.toBe(personId);
    }
  }
});
