// half a minute of silence, 8 bit mono
export function silence(): string {
  const samples = 8000 * 30;
  const data = new Uint8Array(44 + samples).fill(128);
  const view = new DataView(data.buffer);
  const tag = (at: number, text: string) =>
    [...text].forEach((letter, index) => view.setUint8(at + index, letter.charCodeAt(0)));
  tag(0, 'RIFF');
  view.setUint32(4, 36 + samples, true);
  tag(8, 'WAVEfmt ');
  view.setUint32(16, 16, true);
  view.setUint16(20, 1, true);
  view.setUint16(22, 1, true);
  view.setUint32(24, 8000, true);
  view.setUint32(28, 8000, true);
  view.setUint16(32, 1, true);
  view.setUint16(34, 8, true);
  tag(36, 'data');
  view.setUint32(40, samples, true);
  return URL.createObjectURL(new Blob([data], { type: 'audio/wav' }));
}
