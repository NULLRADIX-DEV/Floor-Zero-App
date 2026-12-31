import inter from '@fontsource-variable/inter/files/inter-latin-wght-normal.woff2?url';
import robotoFlex from '@fontsource-variable/roboto-flex/files/roboto-flex-latin-wght-normal.woff2?url';
import spaceGrotesk from '@fontsource-variable/space-grotesk/files/space-grotesk-latin-wght-normal.woff2?url';

const faces = [
  { family: 'Inter Variable', url: inter, weight: '100 900' },
  { family: 'Roboto Flex Variable', url: robotoFlex, weight: '100 1000' },
  { family: 'Space Grotesk Variable', url: spaceGrotesk, weight: '300 700' },
];

// a font that does not load costs only its letters, never the office
export async function loadFonts(fonts: FontFaceSet): Promise<void> {
  await Promise.allSettled(
    faces.map(async ({ family, url, weight }) => {
      const face = new FontFace(family, `url(${url})`, { weight });
      fonts.add(await face.load());
    }),
  );
}
