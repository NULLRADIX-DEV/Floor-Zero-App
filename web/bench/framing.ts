// where the camera and the ground stand for one part, the reference uses the same
export interface Stage {
  x: number;
  y: number;
  z: number;
  distance: number;
  azimuth: number;
  polar: number;
  ground: { x: number; y: number; z: number; size: number };
}

interface Corner {
  x: number;
  y: number;
  z: number;
}

const halfHeight = (13 * Math.PI) / 180;

export function pieceStage(kind: string, yaw: number, min: Corner, max: Corner): Stage {
  const x = (min.x + max.x) / 2;
  const y = (min.y + max.y) / 2;
  const z = (min.z + max.z) / 2;
  const radius = Math.hypot(max.x - min.x, max.y - min.y, max.z - min.z) / 2;
  // a desk is seen from its seat
  const front = kind === 'desk' ? yaw + Math.PI : yaw;
  return {
    x,
    y,
    z,
    distance: Math.max(1.2, (radius / Math.sin(halfHeight)) * 1.05),
    azimuth: front + 0.55,
    polar: 1.05,
    ground: { x, y: Math.min(0, min.y - 0.002), z, size: Math.max(8, radius * 4) },
  };
}

// a figure stands in the corridor
export const figurePlace = { x: 17, z: 8 } as const;

export const figureStage: Stage = {
  ...figurePlace,
  y: 0.85,
  distance: 5.2,
  azimuth: 0.55,
  polar: 1.25,
  ground: { ...figurePlace, y: 0, size: 8 },
};
