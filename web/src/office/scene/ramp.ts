import { Color, SRGBColorSpace } from 'three';

// the steps of the house palette in 255ths: the level and the cool channel above it
const stops = [
  [12, 13],
  [19, 21],
  [36, 40],
  [70, 75],
  [132, 139],
  [250, 251],
] as const;

const float = (bytes: number) => (bytes / 255).toFixed(6);
const [floorStop] = stops;
const [topLevel] = stops.at(-1)!;

// behind everything that the dotted view does not draw
export const voidColor = new Color().setRGB(
  floorStop[0] / 255,
  floorStop[0] / 255,
  floorStop[1] / 255,
  SRGBColorSpace,
);

const steps = stops.slice(1).map(([level, cool], index) => {
  const [from, under] = stops[index]!;
  const way = `clamp((at - ${float(from)}) / ${float(level - from)}, 0., 1.)`;
  return `  lift += ${float(cool - level - (under - from))} * ${way};`;
});

// every tone of the dotted view lies on this ramp, none below void, none above near
export const rampChunk = /* glsl */ `
const float voidLevel = ${float(floorStop[0])};
const float nearLevel = ${float(topLevel)};
vec3 onRamp(float level) {
  float at = clamp(level, voidLevel, nearLevel);
  float lift = ${float(floorStop[1] - floorStop[0])};
${steps.join('\n')}
  return vec3(at, at, at + lift);
}`;

// light that adds up in the solid view lies over the ground in the dotted one
export const inkChunk = /* glsl */ `
${rampChunk}
vec4 ink(vec3 glow, float amount, float dots) {
  float cover = clamp(amount, 0., 1.);
  return mix(vec4(glow * amount, 0.), vec4(onRamp(nearLevel) * cover, cover), dots);
}`;
