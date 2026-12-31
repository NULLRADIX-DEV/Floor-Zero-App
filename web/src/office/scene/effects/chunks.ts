export const noiseChunk = /* glsl */ `
float noise(float at) {
  return fract(sin(at) * 43758.5);
}`;

export const discChunk = /* glsl */ `
if (length(gl_PointCoord - .5) > .5) discard;`;
