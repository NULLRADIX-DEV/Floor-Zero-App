import { vi } from 'vitest';
import type {
  MountOffice,
  Office,
  OfficeEvents,
  OfficeKey,
  OfficeStart,
} from '../../src/office/office';
import type { LoadOffice } from '../../src/stage/officeStage';

const key = (name: string, label: string, hold?: boolean) => ({
  key: name,
  name: label,
  hold,
  run: vi.fn<OfficeKey['run']>(),
});

// an office without a picture, the test says what it tells
export function fakeOffice() {
  let events: OfficeEvents;
  const hosts: HTMLElement[] = [];
  const starts: OfficeStart[] = [];
  const keys = {
    v: key('v', 'Ansicht wechseln'),
    w: key('w', 'Vorwärts gehen', true),
    escape: key('Escape', 'Einen Schritt zurück'),
    plus: key('+', 'Näher heran'),
    left: key('ArrowLeft', 'Blick nach links'),
  };
  const office = {
    keys: Object.values(keys),
    update: vi.fn<Office['update']>(),
    tell: vi.fn<Office['tell']>(),
    say: vi.fn<Office['say']>(),
    go: vi.fn<Office['go']>(),
    view: vi.fn<Office['view']>(),
    act: vi.fn<Office['act']>(),
    streams: vi.fn<Office['streams']>(),
    motion: vi.fn<Office['motion']>(),
    cover: vi.fn<Office['cover']>(),
    where: vi.fn<Office['where']>(() => new DOMRect(1, 2, 3, 4)),
    pause: vi.fn<Office['pause']>(),
    destroy: vi.fn<Office['destroy']>(),
  } satisfies Office;
  const mount = vi.fn<MountOffice>((host, told, start) => {
    events = told;
    hosts.push(host);
    starts.push(start);
    return office;
  });
  const load = vi.fn<LoadOffice>(() => Promise.resolve({ mountOffice: mount }));
  return { load, mount, office, keys, hosts, starts, tell: () => events };
}
