import { spreads } from '../../camera/shots';
import type { MakeView } from '../../scene/scene';

// glass, light cones and drawn edges belong to the solid look alone
export const solidView: MakeView = (scene) => {
  const { glass, cone, line } = scene.materials;
  const clear = glass.opacity;
  const share = (part: number) => {
    glass.opacity = clear * part;
    for (const material of [glass, cone, line]) material.visible = part > 0;
  };
  return {
    id: 'solid',
    ready: scene.load(),
    spread: spreads.solid,
    share,
    step() {},
    destroy: () => share(1),
  };
};
