import { describe, expect, it } from 'vitest';
import { formatMoney } from './formatMoney';

describe('formatMoney', () => {
  it('formats decimal strings as whole pounds with separators', () => {
    expect(formatMoney('26150000.00')).toBe('£26,150,000');
  });

  it('rounds to the nearest pound', () => {
    expect(formatMoney(261499.5)).toBe('£261,500');
  });

  it('shows a dash for missing values', () => {
    expect(formatMoney(null)).toBe('–');
    expect(formatMoney(undefined)).toBe('–');
    expect(formatMoney('not a number')).toBe('–');
  });
});
