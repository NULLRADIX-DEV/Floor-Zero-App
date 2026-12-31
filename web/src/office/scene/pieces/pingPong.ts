import type { Kit, PieceBuilder } from '../kit';

const marking = 0.7605;
const netEdge = 0.84;

function top(kit: Kit): void {
  kit.box(0, 0.73, 0, 2.74, 0.03, 1.52, 0.15, { edge: 0.95 });
  kit.box(0, marking, 0, 2.72, 0.0012, 0.02, 0.9, { edge: 0 });
  for (const side of [-1, 1]) {
    kit.box(0, marking, side * 0.745, 2.72, 0.0012, 0.022, 0.9, { edge: 0 });
    kit.box(side * 1.355, marking, 0, 0.022, 0.0012, 1.5, 0.9, { edge: 0 });
  }
}

function frame(kit: Kit): void {
  for (const x of [-1.05, 1.05]) {
    for (const z of [-0.6, 0.6]) {
      kit.box(x, 0.03, z, 0.045, 0.7, 0.045, 0.45, { finish: 'metal', edge: 0.35 });
      kit.cylinder(x, 0, z - 0.015, 0.03, 0.03, 0.03, 0.1, { sides: 12, edge: 0 });
    }
    kit.box(x, 0.3, 0, 0.03, 0.03, 1.2, 0.45, { finish: 'metal', edge: 0.25 });
  }
}

function net(kit: Kit): void {
  for (const side of [-1, 1])
    kit.box(0, 0.75, side * netEdge, 0.02, 0.17, 0.02, 0.7, { finish: 'metal' });
  for (let index = 0; index <= 42; index += 1) {
    const z = -netEdge + index * 0.04;
    kit.line([0, 0.77, z], [0, 0.912, z], 0.3, true);
  }
  for (let index = 0; index < 5; index += 1) {
    const y = 0.775 + index * 0.028;
    kit.line([0, y, -netEdge], [0, y, netEdge], 0.3, true);
  }
  kit.box(0, 0.908, 0, 0.012, 0.014, 1.68, 0.95, { edge: 0 });
}

const pingPong: PieceBuilder<'pingPong'> = (kit) => {
  top(kit);
  frame(kit);
  net(kit);
};

export default pingPong;
