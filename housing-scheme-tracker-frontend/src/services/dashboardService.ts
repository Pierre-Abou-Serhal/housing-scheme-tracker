import { apiFetch } from './apiClient';
import type { StatusTotals } from './schemeService';
import type { Tenure } from '../utils/schemeMetrics';

/** Response of GET /dashboard (FSD §10.6). */
export interface Dashboard {
  /** Active schemes only (Appraisal, Planning, On site, On hold). */
  headline: {
    activeSchemes: number;
    totalHomes: number;
    totalGdv: string;
    affordableHomes: number;
    affordablePercentHomes: string | null;
    affordablePercentValue: string | null;
  };
  /** Every status except Dropped, in lifecycle order. */
  byStatus: StatusTotals[];
  /** Active schemes only. */
  tenureMix: Record<Tenure, { homes: number; shareOfHomes: string | null }>;
}

export async function getDashboard(): Promise<Dashboard> {
  const { data } = await apiFetch<Dashboard>('/api/v1/dashboard');
  return data;
}
