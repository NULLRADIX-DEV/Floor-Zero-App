import { vi } from 'vitest';
import { Workshop } from '../../src/office/scene/workshopClient';

const real = { office: Workshop.prototype.office, dots: Workshop.prototype.dots };

async function build() {
  const workshop = new Workshop();
  const office = await real.office.call(workshop);
  const dots = await real.dots.call(workshop);
  workshop.close();
  return { office, dots };
}

let built: ReturnType<typeof build> | undefined;

// the worker takes a second for the office, so the tests of a file share one
export const buildOffice = () => (built ??= build());

// the first answer of each office comes without its worker, a rebuild asks the worker again
function share<T>(part: 'office' | 'dots', ready: () => Promise<T>): void {
  const served = new WeakSet<Workshop>();
  const ask = real[part] as () => Promise<T>;
  vi.spyOn(Workshop.prototype, part).mockImplementation(async function (this: Workshop) {
    if (served.has(this)) return ask.call(this) as never;
    served.add(this);
    // the picture frees the arrays it has uploaded, so each office gets its own
    return structuredClone(await ready()) as never;
  });
}

export function shareBuiltOffice(): void {
  share('office', async () => (await buildOffice()).office);
  share('dots', async () => (await buildOffice()).dots);
}
