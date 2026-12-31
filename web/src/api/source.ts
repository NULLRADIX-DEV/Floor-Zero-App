import {
  HttpTransportType,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type HubConnection,
  type IHttpConnectionOptions,
} from '@microsoft/signalr';
import { askHost, call } from './call';
import { storedSecret } from './secret';
import type { LiveBatch } from './types.gen';

// ended: the connection stands, lost: it does not, closed: the secret is old
export type StreamEnd = 'ended' | 'lost' | 'closed';

export interface LiveSource {
  // what the head says about a company that is not real
  label?: string;
  // the host answers every follow at once with a batch, also an empty one
  follow(
    epoch: string | null,
    after: number,
    onBatch: (batch: LiveBatch) => void,
    onEnd: (end: StreamEnd) => void,
  ): () => void;
  call: typeof call;
}

export type Hub = Pick<HubConnection, 'state' | 'start' | 'stream'>;

export function buildHub(url: string, options: IHttpConnectionOptions = {}): HubConnection {
  return (
    new HubConnectionBuilder()
      .withUrl(url, {
        skipNegotiation: true,
        transport: HttpTransportType.WebSockets,
        accessTokenFactory: () => storedSecret() ?? '',
        ...options,
      })
      // the default level writes the address with the secret into the console
      .configureLogging(LogLevel.Warning)
      .build()
  );
}

export function hostSource(hub: Hub = buildHub('/live')): LiveSource {
  let starting: Promise<StreamEnd | null> | null = null;

  // the socket carries the secret in its address, so the host has to accept it first
  async function open(): Promise<StreamEnd | null> {
    const answer = await askHost();
    if (answer !== 'accepted') return answer === 'refused' ? 'closed' : 'lost';
    return hub.start().then(
      () => null,
      () => 'lost' as const,
    );
  }

  function connected(): Promise<StreamEnd | null> {
    if (hub.state === HubConnectionState.Connected) return Promise.resolve(null);
    starting ??= open().finally(() => (starting = null));
    return starting;
  }

  return {
    call,
    follow(epoch, after, onBatch, onEnd) {
      let stopped = false;
      let dispose = () => {};
      // the hub ends its streams before it changes its state
      const ended = () =>
        queueMicrotask(() => onEnd(hub.state === HubConnectionState.Connected ? 'ended' : 'lost'));

      void connected().then((failure) => {
        if (stopped) return;
        if (failure) return onEnd(failure);
        const stream = hub.stream<LiveBatch>('Follow', epoch, after);
        const subscription = stream.subscribe({ next: onBatch, error: ended, complete: ended });
        dispose = () => subscription.dispose();
      });

      return () => {
        stopped = true;
        dispose();
      };
    },
  };
}
