import {
  BufferAttribute,
  BufferGeometry,
  CanvasTexture,
  Group,
  Mesh,
  MeshBasicMaterial,
  PlaneGeometry,
  Points,
  ShaderMaterial,
  SRGBColorSpace,
} from 'three';
import { floorSize } from '../../floor/rooms';
import { between, randomOf } from '../../random';
import { tone } from '../../tone';
import { uniformsOf, type Shared } from '../shared';
import { discChunk } from './chunks';
import { free, type Effect } from './effect';

const height = -0.36;
const nameOpacity = 0.13;
const name = 'FLOOR ZERO';
const font = '640 270px "Roboto Flex Variable"';

// one dot per metre in front and to the right of the floor
function dots(): BufferGeometry {
  const random = randomOf('ground');
  const places: number[] = [];
  const bright: number[] = [];
  const cells: [number, number][] = [];
  for (let x = -6; x < floorSize.width + 26; x += 1)
    for (let z = -4; z < floorSize.depth + 24; z += 1)
      if (x > floorSize.width || z > floorSize.depth) cells.push([x, z]);
  for (const [x, z] of cells) {
    places.push(x + between(random, -0.08, 0.08), height, z + between(random, -0.08, 0.08));
    bright.push(random());
  }
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new BufferAttribute(new Float32Array(places), 3));
  geometry.setAttribute('s', new BufferAttribute(new Float32Array(bright), 1));
  return geometry;
}

const vertexShader = /* glsl */ `
attribute float s;
uniform float uPixels;
uniform float uDots;
uniform vec2 uFloor;
varying float vBright;
void main() {
  vec4 seen = modelViewMatrix * vec4(position, 1.);
  gl_Position = projectionMatrix * seen;
  gl_PointSize = max(1.2, uPixels * .035 / -seen.z);
  float away = max(position.x - uFloor.x, position.z - uFloor.y);
  vBright = (1. - uDots) * (.1 + .25 * s) * smoothstep(22., 2., away);
}`;

const fragmentShader = /* glsl */ `
varying float vBright;
void main() {
  ${discChunk}
  gl_FragColor = vec4(vec3(.7), vBright);
}`;

function nameTexture(): CanvasTexture {
  const canvas = document.createElement('canvas');
  canvas.width = 2048;
  canvas.height = 300;
  const brush = canvas.getContext('2d')!;
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.anisotropy = 8;
  const paint = () => {
    brush.resetTransform();
    brush.clearRect(0, 0, canvas.width, canvas.height);
    brush.fillStyle = tone(1);
    brush.textBaseline = 'middle';
    brush.font = font;
    // stretched over the whole width of the floor
    brush.scale(canvas.width / brush.measureText(name).width, 1);
    brush.fillText(name, 0, canvas.height * 0.54);
    texture.needsUpdate = true;
  };
  paint();
  // a font that fails leaves the name in the usual one
  void document.fonts.load(font).then(paint, () => {});
  return texture;
}

export function createGround(shared: Shared): Effect {
  const points = new Points(
    dots(),
    new ShaderMaterial({
      uniforms: { ...uniformsOf(shared), uFloor: { value: [floorSize.width, floorSize.depth] } },
      transparent: true,
      depthWrite: false,
      vertexShader,
      fragmentShader,
    }),
  );
  const texture = nameTexture();
  const lettering = new MeshBasicMaterial({ map: texture, transparent: true, depthWrite: false });
  const sign = new Mesh(new PlaneGeometry(floorSize.width, 5), lettering);
  sign.rotation.x = -Math.PI / 2;
  sign.position.set(floorSize.width / 2, height + 0.01, floorSize.depth + 4);
  const object = new Group();
  object.add(points, sign);
  return {
    object,
    step: () => {
      object.visible = shared.dots.value < 1;
      lettering.opacity = nameOpacity * (1 - shared.dots.value);
    },
    destroy() {
      free(object);
      texture.dispose();
    },
  };
}
