// the short way round, between -pi and pi
export const wrap = (angle: number): number => Math.atan2(Math.sin(angle), Math.cos(angle));
