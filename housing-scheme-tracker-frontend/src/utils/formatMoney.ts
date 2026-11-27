const gbp = new Intl.NumberFormat('en-GB', {
  style: 'currency',
  currency: 'GBP',
  maximumFractionDigits: 0,
});

/**
 * Formats a money amount for display: GBP, whole pounds, thousands separators (FSD §7.5 / §4.2).
 * Accepts the API's decimal strings (for example "26150000.00") or numbers.
 * Returns "–" when the value is missing or undefined (FSD §4.2).
 */
export function formatMoney(value: string | number | null | undefined): string {
  if (value === null || value === undefined || value === '') {
    return '–';
  }

  const amount = typeof value === 'number' ? value : Number(value);
  return Number.isFinite(amount) ? gbp.format(amount) : '–';
}
