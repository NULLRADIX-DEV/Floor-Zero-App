import { createWorkshop, installed, installedMakers, respond, type Request } from './workshop';
import { loadFonts } from './workshopFonts';

const perform = createWorkshop(installed(), installedMakers());
const fonts = loadFonts((self as unknown as { fonts: FontFaceSet }).fonts);

self.onmessage = async ({ data }: MessageEvent<Request>) => {
  await fonts;
  respond(self, perform, data);
};
