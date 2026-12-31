import type { PoseId } from '../figure/poseId';

export interface Point {
  x: number;
  z: number;
}

export type RoomId =
  | 'ceo'
  | 'plan'
  | 'lead'
  | 'archive'
  | 'server'
  | 'dev'
  | 'quality'
  | 'media'
  | 'business'
  | 'freelance'
  | 'pause';

export interface Room {
  id: RoomId;
  title: string;
  left: number;
  back: number;
  right: number;
  front: number;
}

export interface Seat {
  id: string;
  x: number;
  z: number;
  yaw: number;
  height: number;
  room: RoomId;
  entries: readonly Point[];
  chair: boolean;
}

export interface Spot {
  id: string;
  x: number;
  z: number;
  yaw: number;
  pose: PoseId;
  seat: Seat | null;
  label: string;
  pair: string | null;
}

export type ScreenKind =
  | 'editor'
  | 'website'
  | 'drawing'
  | 'numbers'
  | 'model'
  | 'film'
  | 'document'
  | 'terminal'
  | 'game';
