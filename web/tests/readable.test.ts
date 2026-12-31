import { expect, test } from 'vitest';
import { readable } from '../src/parts/readable';

test('characters_that_show_nothing_are_written_out', () => {
  for (const code of [0x3164, 0x115f, 0x2800, 0x034f, 0xfe0f, 0x202e, 0x200b]) {
    const hex = code.toString(16).toUpperCase().padStart(4, '0');
    expect(readable(`a${String.fromCodePoint(code)}b`)).toBe(`a⟨U+${hex}⟩b`);
  }
  expect(readable('ein Satz\r\n\tmit Umlauten äöü')).toBe('ein Satz\n\tmit Umlauten äöü');
});
