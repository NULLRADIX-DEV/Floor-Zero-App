const layout =
  /^(?:all|(?:(?:min|max)-)?(?:width|height|inline-size|block-size)|top|right|bottom|left|inset|margin|padding|gap|flex|font|line-height)\b/;

const matches = (code: string, ...patterns: RegExp[]) =>
  patterns.flatMap((pattern) => [...code.matchAll(pattern)].map(([found]) => found.trim()));

const entriesOf = (code: string, declaration: RegExp) =>
  [...code.matchAll(declaration)].flatMap(([, value]) =>
    value!
      .split(/,(?![^(]*\))/)
      .map((entry) => entry.trim())
      .filter((entry) => entry && entry !== 'none'),
  );

export function foreignTimes(code: string): string[] {
  const transitions = entriesOf(code, /\btransition(?::\s+|\s*=\s*)['"`]?([^;'"`}]*)/g);
  const properties = entriesOf(code, /\btransition-property:\s*([^;}]*)/g);

  return [
    ...matches(
      code,
      /(?<![\w-])[\d.]*\d(?:ms|s)\b/g,
      /cubic-bezier/g,
      /\bduration\b(?!:\s*var\(--move)/gi,
      /-timing-function:(?!\s*var\(--ease\))[^;}]*/g,
      /\bset(?:Timeout|Interval)\b/g,
      /\.animate\(/g,
      /\bimport(?!\s+type\b)[^;'"]*['"]svelte\/(?:transition|animate|motion|easing)['"]/g,
    ),
    ...transitions.filter((entry) => !entry.includes('var(--ease)')),
    ...[...transitions, ...properties].flatMap((entry) => entry.match(layout) ?? []),
  ];
}

export function waitsForAnimation(code: string): string[] {
  return matches(
    code,
    /\.finished\b/g,
    /\bonfinish\b/g,
    /addEventListener\(\s*['"]finish['"]/g,
    /\bon(?:intro|outro)end\b/g,
    /\b(?:on)?(?:transition|animation)end\b/g,
    /\bstartViewTransition\b/g,
  );
}
