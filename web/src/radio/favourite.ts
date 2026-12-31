import { randomOf } from '../office/random';
import stations from './stations.json';

export type Station = (typeof stations)[number];

export const stationOf = (person: string): Station =>
  stations[Math.floor(randomOf(`radio:${person}`)() * stations.length)]!;
