import { describe, expect, test } from 'vitest';
import { blocksOf, placeComments } from '../src/views/plans/blocks';

const markdown = [
  '## Ziel',
  '',
  'Die Summe einer Spalte ausgeben,',
  'auch mit Semikolon.',
  '',
  '- lesen',
  '- addieren',
  '',
  '| Feld | Art |',
  '| --- | --- |',
  '| a | Zahl |',
  '',
  '```cs',
  'var sum = 0;',
  '',
  'sum++;',
  '```',
].join('\n');

const comment = (block: number, quote: string, text = 'Passt nicht.') => ({
  block,
  quote,
  text,
  at: '2026-01-15T12:00:00.000Z',
});

describe('blocksOf', () => {
  test('cuts_the_text_into_numbered_blocks', () => {
    const blocks = blocksOf(markdown);

    expect(blocks.map(({ kind, number }) => [number, kind])).toEqual([
      [1, 'heading'],
      [2, 'paragraph'],
      [3, 'list'],
      [4, 'table'],
      [5, 'code'],
    ]);
    expect(blocks[1]!.source).toBe('Die Summe einer Spalte ausgeben,\nauch mit Semikolon.');
    expect(blocks[4]!.source).toContain('sum++;');
  });

  test('quote_is_the_first_200_characters', () => {
    const [block] = blocksOf('a'.repeat(250));

    expect(block!.quote).toBe('a'.repeat(200));
  });

  test('nothing_gives_no_blocks', () => {
    expect(blocksOf('\n\n')).toEqual([]);
  });
});

describe('placeComments', () => {
  test('comment_sticks_to_its_paragraph', () => {
    const blocks = blocksOf('Ein neuer Absatz.\n\nErster Absatz.\n\nZweiter Absatz.');
    const placed = placeComments(blocks, [comment(1, 'Erster Absatz.')]);

    expect(placed.at.get(2)).toEqual([comment(1, 'Erster Absatz.')]);
    expect(placed.earlier).toEqual([]);
  });

  test('a_changed_paragraph_leaves_the_comment_for_the_end', () => {
    const placed = placeComments(blocksOf('Neu geschrieben.'), [comment(1, 'Alt.')]);

    expect(placed.at.size).toBe(0);
    expect(placed.earlier).toEqual([comment(1, 'Alt.')]);
  });

  test('of_two_equal_blocks_the_nearest_number_wins', () => {
    const blocks = blocksOf('Gleich.\n\nAnders.\n\nGleich.');

    expect([...placeComments(blocks, [comment(3, 'Gleich.')]).at.keys()]).toEqual([3]);
  });
});
