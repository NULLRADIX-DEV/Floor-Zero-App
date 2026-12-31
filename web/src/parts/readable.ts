// Invisible and direction changing characters would hide what a call does
export const readable = (text: string): string =>
  text
    .replaceAll('\r\n', '\n')
    .replace(
      /(?![\n\t])[\p{Cc}\p{Cf}\p{Zl}\p{Zp}\p{Default_Ignorable_Code_Point}\u2800]/gu,
      (hidden) => `⟨U+${hidden.codePointAt(0)!.toString(16).toUpperCase().padStart(4, '0')}⟩`,
    );

export const isShortened = (call: string): boolean =>
  / \[\.\.\. \d+ Zeichen fehlen \.\.\.\] /.test(call);
