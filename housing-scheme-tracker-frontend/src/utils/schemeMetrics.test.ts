import { describe, expect, it } from 'vitest';
import { calculateTotals } from './schemeMetrics';

describe('calculateTotals', () => {
  it('matches the BRD §10 worked example and the API', () => {
    const totals = calculateTotals({
      socialRent: { homes: 20, averageValue: '150000' },
      affordableRent: { homes: 10, averageValue: '180000' },
      sharedOwnership: { homes: 15, averageValue: '250000' },
      marketSale: { homes: 55, averageValue: '320000' },
    });

    expect(totals.totalHomes).toBe(100);
    expect(totals.totalGdv).toBe('26150000.00');
    expect(totals.gdv.sharedOwnership).toBe('3750000.00');
    expect(totals.affordableHomes).toBe(45);
    expect(totals.affordablePercentHomes).toBe('45.0000');
    expect(totals.affordablePercentValue).toBe('32.6960');
  });

  it('keeps pence exact', () => {
    const totals = calculateTotals({
      socialRent: { homes: 3, averageValue: '0.10' },
      affordableRent: { homes: 3, averageValue: '0.20' },
      sharedOwnership: { homes: 0, averageValue: '' },
      marketSale: { homes: 0, averageValue: '' },
    });

    expect(totals.totalGdv).toBe('0.90');
  });

  it('gives no percentages when there are no homes, and ignores values without homes', () => {
    const totals = calculateTotals({
      socialRent: { homes: 0, averageValue: '999' },
      affordableRent: { homes: 0, averageValue: '' },
      sharedOwnership: { homes: 0, averageValue: '' },
      marketSale: { homes: 0, averageValue: 'not a number' },
    });

    expect(totals.totalGdv).toBe('0.00');
    expect(totals.affordablePercentHomes).toBeNull();
    expect(totals.affordablePercentValue).toBeNull();
  });
});
