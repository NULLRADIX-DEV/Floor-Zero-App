export interface Fitted {
  id: string;
  width: number;
  keep: number; // the lowest goes into the menu first
}

export interface Row {
  fixed: readonly number[]; // what never leaves the row
  more: number; // the button of the menu
  gap: number;
  frame: number; // border and padding
}

const rowWidth = (widths: readonly number[], { gap, frame }: Row) =>
  widths.reduce((sum, width) => sum + width, frame + gap * Math.max(0, widths.length - 1));

export const wholeRow = (buttons: readonly Fitted[], row: Row): number =>
  rowWidth([...row.fixed, ...buttons.map(({ width }) => width)], row);

// which buttons find no place in the given width
export function overflow(buttons: readonly Fitted[], row: Row, room: number): string[] {
  if (wholeRow(buttons, row) <= room) return [];
  const kept = [...buttons].sort((one, other) => other.keep - one.keep);
  const out: string[] = [];
  while (kept.length && rowWidth([...row.fixed, row.more, ...kept.map((b) => b.width)], row) > room)
    out.push(kept.pop()!.id);
  return out;
}
