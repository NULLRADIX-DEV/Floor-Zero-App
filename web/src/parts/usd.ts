const money = new Intl.NumberFormat('de-DE', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export const usd = (amount: number): string => `${money.format(amount)} $`;
