import type { PieceBuilder } from '../kit';
import { pinNotes } from '../parts/taskWall/notes';
import { stand } from '../parts/taskWall/stand';

const taskWall: PieceBuilder<'taskWall'> = (kit, piece, random) => {
  stand(kit);
  pinNotes(kit, random);
};

export default taskWall;
