import type { LiveSource, StreamEnd } from '../../src/api/source';
import type { LiveBatch } from '../../src/api/types.gen';

export interface Follow {
  epoch: string | null;
  after: number;
  stopped: boolean;
  batch(batch: LiveBatch): void;
  end(end: StreamEnd): void;
}

export class ScriptedSource implements LiveSource {
  readonly follows: Follow[] = [];
  answer: () => Promise<never> = () => Promise.reject(new Error('no answer scripted'));
  readonly call: LiveSource['call'] = () => this.answer();

  get last(): Follow {
    return this.follows.at(-1)!;
  }

  follow: LiveSource['follow'] = (epoch, after, onBatch, onEnd) => {
    const follow: Follow = { epoch, after, stopped: false, batch: onBatch, end: onEnd };
    this.follows.push(follow);
    return () => {
      follow.stopped = true;
    };
  };
}
