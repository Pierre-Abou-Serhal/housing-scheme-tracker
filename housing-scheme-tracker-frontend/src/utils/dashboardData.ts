import type { Dashboard } from '../services/dashboardService';
import { tenureLabels, tenures, type Tenure } from './schemeMetrics';
import { statusLabels, type SchemeStatus } from './schemeStatus';

/** One bar of a status chart: a value per tenure, plus the total and the scheme count. */
export type StatusChartRow = Record<Tenure, number> & {
  status: SchemeStatus;
  label: string;
  total: number;
  schemeCount: number;
};

/**
 * Rows for "Homes by status" or "GDV by status" (FSD §5.3): one per status, in the order the API gives
 * (lifecycle order, Dropped left out), split by tenure.
 */
export function statusChartRows(byStatus: Dashboard['byStatus'], measure: 'homes' | 'gdv'): StatusChartRow[] {
  return byStatus.map((row) => {
    const values = Object.fromEntries(
      tenures.map((tenure) => [tenure, measure === 'homes' ? row.byTenure[tenure].homes : Number(row.byTenure[tenure].gdv)]),
    ) as Record<Tenure, number>;

    return {
      ...values,
      status: row.status,
      label: statusLabels[row.status],
      total: measure === 'homes' ? row.totalHomes : Number(row.totalGdv),
      schemeCount: row.schemeCount,
    };
  });
}

export interface TenureMixRow {
  tenure: Tenure;
  label: string;
  homes: number;
  /** Share of homes in percent, or null when there are no homes. */
  share: number | null;
}

/** Rows for the tenure mix chart (FSD §5.3). */
export function tenureMixRows(mix: Dashboard['tenureMix']): TenureMixRow[] {
  return tenures.map((tenure) => ({
    tenure,
    label: tenureLabels[tenure],
    homes: mix[tenure].homes,
    share: mix[tenure].shareOfHomes === null ? null : Number(mix[tenure].shareOfHomes),
  }));
}

const compact = new Intl.NumberFormat('en-GB', {
  style: 'currency',
  currency: 'GBP',
  notation: 'compact',
  maximumFractionDigits: 1,
});

/** Short money for chart axes, for example "£26.2m". Full values appear in tooltips and tables. */
export function formatCompactMoney(value: number): string {
  return compact.format(value);
}
