import type { OfficePerson } from '../state';

export type Named = Pick<
  OfficePerson,
  'id' | 'role' | 'team' | 'name' | 'title' | 'doing' | 'hand'
>;

export const waiting = 'wartet auf dich';

export function spokenName({ name, title, doing, hand }: Named): string {
  const who = title ? `${name}, ${title}` : name;
  const what = doing ? `${who}: ${doing}` : who;
  return hand ? `${what}, ${waiting}` : what;
}

const longest = 120;
const longestFromAfar = 46;

// far away only short words are said aloud
export function bubble(speech: string, afar: boolean): string {
  if (afar && speech.length > longestFromAfar) return '';
  const letters = Array.from(speech);
  return letters.length > longest ? `${letters.slice(0, longest).join('')}…` : speech;
}
