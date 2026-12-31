import type { PoseOf } from '../pose';
import type { PoseId } from '../poseId';
import { cheer, cheerSeated, dance, slump, slumpStanding, wave } from './feeling';
import { box, hold, pingPong, play, stretch, talk, talkSeated } from './pause';
import { lean, rest, sofa, stand } from './place';
import { draw, hand, reach, read, search, think, type, watch } from './work';

export const poses: Record<PoseId, PoseOf> = {
  type,
  read,
  rest,
  think,
  lean,
  hand,
  talk,
  talkSeated,
  sofa,
  stand,
  draw,
  search,
  watch,
  pingPong,
  play,
  box,
  stretch,
  hold,
  reach,
  cheer,
  cheerSeated,
  slump,
  slumpStanding,
  wave,
  dance,
};
