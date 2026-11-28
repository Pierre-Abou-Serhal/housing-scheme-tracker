import Decimal from 'decimal.js';

export type Tenure = 'socialRent' | 'affordableRent' | 'sharedOwnership' | 'marketSale';

export const tenures: Tenure[] = ['socialRent', 'affordableRent', 'sharedOwnership', 'marketSale'];

export const tenureLabels: Record<Tenure, string> = {
  socialRent: 'Social rent',
  affordableRent: 'Affordable rent',
  sharedOwnership: 'Shared ownership',
  marketSale: 'Market sale',
};

/** Social rent, affordable rent and shared ownership are affordable (BRD A-2). */
export const affordableTenures: Tenure[] = ['socialRent', 'affordableRent', 'sharedOwnership'];

export interface TenureLineInput {
  homes: number;
  averageValue: string;
}

export interface LiveTotals {
  gdv: Record<Tenure, string>;
  totalHomes: number;
  totalGdv: string;
  affordableHomes: number;
  /** Percentages as decimal strings, or null when they cannot be worked out (FSD §4.2). */
  affordablePercentHomes: string | null;
  affordablePercentValue: string | null;
}

/**
 * The scheme form's live totals (FSD §5.6), worked out with exact decimals so the preview matches the
 * API's figures (TSD §2.3). The API is still the source of truth once saved.
 */
export function calculateTotals(lines: Record<Tenure, TenureLineInput>): LiveTotals {
  let totalHomes = 0;
  let affordableHomes = 0;
  let totalGdv = new Decimal(0);
  let affordableGdv = new Decimal(0);
  const gdv = {} as Record<Tenure, string>;

  for (const tenure of tenures) {
    const { homes, averageValue } = lines[tenure];
    const value = homes > 0 ? new Decimal(homes).times(safeDecimal(averageValue)).toDecimalPlaces(2) : new Decimal(0);
    gdv[tenure] = value.toFixed(2);
    totalHomes += homes;
    totalGdv = totalGdv.plus(value);
    if (affordableTenures.includes(tenure)) {
      affordableHomes += homes;
      affordableGdv = affordableGdv.plus(value);
    }
  }

  return {
    gdv,
    totalHomes,
    totalGdv: totalGdv.toFixed(2),
    affordableHomes,
    affordablePercentHomes: percent(new Decimal(affordableHomes), new Decimal(totalHomes)),
    affordablePercentValue: percent(affordableGdv, totalGdv),
  };
}

function percent(part: Decimal, whole: Decimal): string | null {
  return whole.isZero() ? null : part.dividedBy(whole).times(100).toDecimalPlaces(4, Decimal.ROUND_HALF_UP).toFixed(4);
}

function safeDecimal(value: string): Decimal {
  try {
    return new Decimal(value || 0);
  } catch {
    return new Decimal(0);
  }
}
