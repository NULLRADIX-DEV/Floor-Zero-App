import { Color, MeshBasicMaterial, SRGBColorSpace, Vector2, type Texture } from 'three';
import { cellsChunk, dotAtChunk } from '../chunks';
import { rampChunk } from '../ramp';
import type { Shared } from '../shared';

export interface Picture {
  map: Texture;
  width: number; // metres
  height: number;
  light: boolean; // a light board is dimmed and turned around behind the dots
}

const head = /* glsl */ `
uniform float uDots;
uniform float uTurned;
uniform vec2 uPictureSize;
${cellsChunk}
${dotAtChunk}
${rampChunk}
`;

const sample = /* glsl */ `
if (uDots > .5) {
  vec2 n = cells(uPictureSize, vec2(460.), 2.6);
  float level = log2(float(textureSize(map, 0).x) / n.x) - .6;
  vec4 c = textureLod(map, (floor(vMapUv * n) + .5) / n, level);
  vec3 dark = max(c.rgb - .012, 0.) * 1.7;
  vec3 turned = vec3(max(.5 - c.r, 0.) * 1.6);
  diffuseColor.rgb = mix(dark, turned, uTurned) * dotAt(vMapUv, n) + .004;
} else diffuseColor *= texture2D(map, vMapUv);`;

export function pictureMaterial(shared: Shared, picture: Picture): MeshBasicMaterial {
  const tint = picture.light
    ? new Color().setRGB(180 / 255, 180 / 255, 184 / 255, SRGBColorSpace)
    : new Color(1, 1, 1);
  const material = new MeshBasicMaterial({ map: picture.map, color: tint, toneMapped: false });
  material.onBeforeCompile = (shader) => {
    Object.assign(shader.uniforms, {
      uDots: shared.dots,
      uZoom: shared.zoom,
      uTurned: { value: picture.light ? 1 : 0 },
      uPictureSize: { value: new Vector2(picture.width, picture.height) },
    });
    shader.fragmentShader =
      head +
      shader.fragmentShader
        .replace('#include <map_fragment>', sample)
        .replace(
          '#include <dithering_fragment>',
          'if (uDots > .5) gl_FragColor.rgb = onRamp(gl_FragColor.g);',
        );
  };
  return material;
}
