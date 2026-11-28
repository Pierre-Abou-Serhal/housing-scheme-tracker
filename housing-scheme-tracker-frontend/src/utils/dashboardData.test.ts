import { describe, expect, it } from 'vitest';
import type { Dashboard } from '../services/dashboardService';
import { formatCompactMoney, statusChartRows, tenureMixRows } from './dashboardData';

const byTenure = (social: number, market: number) => ({
  socialRent: { homes: social, gdv: String(social * 100000) },
  affordableRent: { homes: 0, gdv: '0.00' },
  sharedOwnership: { homes: 0, gdv: '0.00' },
  marketSale: { homes: market, gdv: String(market * 300000) },
});

const byStatus: Dashboard['byStatus'] = [
  { status: 'APPRAISAL', schemeCount: 1, totalHomes: 100, totalGdv: '24000000.00', byTenure: byTenure(30, 70) },
  { status: 'ON_HOLD', schemeCount: 0, totalHomes: 0, totalGdv: '0.00', byTenure: byTenure(0, 0) },
];

describe('statusChartRows', () => {
  it('splits homes by tenure, keeping status order and labels', () => {
    const rows = statusChartRows(byStatus, 'homes');

    expect(rows.map((row) => row.label)).toEqual(['Appraisal', 'On hold']);
    expect(rows[0]).toMatchObject({ status: 'APPRAISAL', socialRent: 30, marketSale: 70, total: 100, schemeCount: 1 });
  });

  it('uses GDV as numbers for the GDV chart', () => {
    const rows = statusChartRows(byStatus, 'gdv');

    expect(rows[0]).toMatchObject({ socialRent: 3000000, marketSale: 21000000, total: 24000000 });
  });
});

describe('tenureMixRows', () => {
  it('gives each tenure its homes and share, with null when undefined', () => {
    const rows = tenureMixRows({
      socialRent: { homes: 30, shareOfHomes: '30.0000' },
      affordableRent: { homes: 0, shareOfHomes: '0.0000' },
      sharedOwnership: { homes: 0, shareOfHomes: null },
      marketSale: { homes: 70, shareOfHomes: '70.0000' },
    });

    expect(rows.map((row) => row.label)).toEqual(['Social rent', 'Affordable rent', 'Shared ownership', 'Market sale']);
    expect(rows[0]).toMatchObject({ homes: 30, share: 30 });
    expect(rows[2]?.share).toBeNull();
  });
});

describe('formatCompactMoney', () => {
  it('shortens large amounts for axes', () => {
    expect(formatCompactMoney(26150000)).toBe('£26.2m');
    expect(formatCompactMoney(0)).toBe('£0');
  });
});
