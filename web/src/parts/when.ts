const write = (at: Date, zone: string | undefined, parts: Intl.DateTimeFormatOptions) =>
  new Intl.DateTimeFormat('de-DE', { ...parts, timeZone: zone }).format(at);

function dayNumber(at: Date, zone?: string): number {
  const [day, month, year] = write(at, zone, { day: 'numeric', month: 'numeric', year: 'numeric' })
    .split('.')
    .map(Number);
  return Date.UTC(year!, month! - 1, day) / 86_400_000;
}

export function when(at: Date, now: Date, zone?: string): string {
  const time = write(at, zone, { hour: '2-digit', minute: '2-digit' });
  switch (dayNumber(at, zone) - dayNumber(now, zone)) {
    case 0:
      return time;
    case -1:
      return `gestern ${time}`;
    case 1:
      return `morgen ${time}`;
    default:
      return write(at, zone, { day: '2-digit', month: '2-digit' });
  }
}

export const fullTime = (at: Date, zone?: string): string =>
  write(at, zone, { dateStyle: 'full', timeStyle: 'short' });
