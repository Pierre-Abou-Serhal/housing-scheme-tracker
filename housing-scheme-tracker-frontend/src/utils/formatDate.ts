const dateTime = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Europe/London',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
});

const dateOnly = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Europe/London',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
});

/** DD/MM/YYYY HH:mm in UK time (FSD §1.3). Returns "–" for missing values. */
export function formatDateTime(isoUtc: string | null | undefined): string {
  return isoUtc ? dateTime.format(new Date(isoUtc)).replace(',', '') : '–';
}

/** DD/MM/YYYY in UK time (FSD §1.3). Returns "–" for missing values. */
export function formatDate(isoUtc: string | null | undefined): string {
  return isoUtc ? dateOnly.format(new Date(isoUtc)) : '–';
}
