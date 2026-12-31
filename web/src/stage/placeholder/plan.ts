export interface Point {
  x: number;
  y: number;
}

export interface Wall {
  from: Point;
  to: Point;
}

export interface Place extends Point {
  role: string;
}

export const planRatio = 34 / 30;

const across = (y: number, from: number, to: number): Wall => ({
  from: { x: from, y },
  to: { x: to, y },
});

const along = (x: number, from: number, to: number): Wall => ({
  from: { x, y: from },
  to: { x, y: to },
});

export const walls: readonly Wall[] = [
  across(0, 0, 1),
  across(1, 0, 1),
  along(0, 0, 1),
  along(1, 0, 1),

  across(0.233, 0, 0.135),
  across(0.233, 0.168, 0.35),
  across(0.233, 0.382, 0.594),
  across(0.233, 0.626, 0.782),
  across(0.233, 0.815, 0.903),
  across(0.233, 0.935, 1),
  along(0.206, 0, 0.233),
  along(0.412, 0, 0.233),
  along(0.647, 0, 0.233),
  along(0.838, 0, 0.233),

  across(0.3, 0, 0.371),
  across(0.3, 0.412, 0.441),
  across(0.3, 0.5, 1),
  along(0.441, 0.3, 0.5),
  along(0.441, 0.567, 0.747),
  along(0.5, 0.3, 0.357),
  along(0.5, 0.397, 0.503),
  along(0.5, 0.543, 0.653),
  along(0.5, 0.693, 0.747),
  across(0.447, 0.5, 1),
  across(0.597, 0.5, 1),
  across(0.747, 0.5, 1),
  across(0.747, 0, 0.247),
  across(0.747, 0.288, 0.441),
  along(0.324, 0.75, 0.923),
  along(0.324, 0.97, 1),
];

// Spread a little wider than the real desks, so that the names fit
export const places: readonly Place[] = [
  { role: 'cto', x: 0.53, y: 0.09 },
  { role: 'dev-manager', x: 0.22, y: 0.52 },
  { role: 'allrounder', x: 0.11, y: 0.37 },
  { role: 'backend', x: 0.33, y: 0.37 },
  { role: 'devops', x: 0.11, y: 0.65 },
  { role: 'frontend', x: 0.33, y: 0.65 },
  { role: 'tester', x: 0.62, y: 0.35 },
  { role: 'logic-reviewer', x: 0.86, y: 0.35 },
];
