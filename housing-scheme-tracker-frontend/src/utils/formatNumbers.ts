const wholeNumber = new Intl.NumberFormat('en-GB', { maximumFractionDigits: 0 });
const oneDecimal = new Intl.NumberFormat('en-GB', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

/** A count of homes with thousands separators, for example "1,250". */
export function formatHomes(value: number | null | undefined): string {
  return value === null || value === undefined ? '–' : wholeNumber.format(value);
}

/**
 * A percentage to 1 decimal place (FSD §4.2), from the API's decimal string or a number.
 * Returns "–" when it cannot be worked out.
 */
export function formatPercent(value: string | number | null | undefined): string {
  if (value === null || value === undefined || value === '') {
    return '–';
  }
  const amount = typeof value === 'number' ? value : Number(value);
  return Number.isFinite(amount) ? `${oneDecimal.format(amount)}%` : '–';
}
