const number = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 1 });

export const size = (bytes: number): string =>
  bytes < 1024 * 1024
    ? `${number.format(Math.ceil(bytes / 1024))} KB`
    : `${number.format(bytes / 1024 / 1024)} MB`;
