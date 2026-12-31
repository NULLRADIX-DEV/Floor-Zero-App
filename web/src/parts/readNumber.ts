// German input: three digits after a point could mean thousands, so that is refused
export function readNumber(text: string, places = 0): number | null {
  const form = places ? new RegExp(`^\\d+([.,]\\d{1,${places}})?$`) : /^\d+$/;
  const typed = text.trim();
  if (!form.test(typed)) return null;
  const value = Number(typed.replace(',', '.'));
  // a whole number ends up in an int of the host
  return value <= (places ? Number.MAX_SAFE_INTEGER : 2_147_483_647) ? value : null;
}

export const readWarnAt = (text: string): number | null => {
  const mark = readNumber(text);
  return mark !== null && mark >= 50 && mark <= 100 ? mark : null;
};

export const warnAtProblem = 'Bitte eine Zahl von 50 bis 100 eingeben.';
