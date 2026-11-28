import { apiFetch } from './apiClient';
import type { SchemeStatus } from '../utils/schemeStatus';
import type { Tenure } from '../utils/schemeMetrics';

// Shapes of FSD §10.5. Money is a decimal string with 2 places; percentages have 4 places, or null.

export interface TenureFigures {
  homes: number;
  averageValue: string;
  gdv: string;
  shareOfHomes: string | null;
  shareOfGdv: string | null;
}

export interface Metrics {
  totalHomes: number;
  totalGdv: string;
  affordableHomes: number;
  affordableGdv: string;
  affordablePercentHomes: string | null;
  affordablePercentValue: string | null;
  blendedAverageValue: string | null;
}

export interface PersonRef {
  id: string;
  name: string;
}

export interface Scheme {
  id: string;
  name: string;
  addressLine1: string;
  addressLine2: string | null;
  town: string | null;
  postcode: string;
  status: SchemeStatus;
  onHoldFromStatus: SchemeStatus | null;
  tenures: Record<Tenure, TenureFigures>;
  metrics: Metrics;
  allowedTransitions: SchemeStatus[];
  version: number;
  createdAt: string;
  createdBy: PersonRef;
  updatedAt: string;
  updatedBy: PersonRef;
}

export interface SchemeSummary {
  id: string;
  name: string;
  town: string | null;
  postcode: string;
  status: SchemeStatus;
  onHoldFromStatus: SchemeStatus | null;
  metrics: Metrics;
  updatedAt: string;
}

export interface TenureTotal {
  homes: number;
  gdv: string;
}

export interface Totals {
  totalHomes: number;
  totalGdv: string;
  affordableHomes: number;
  affordablePercentHomes: string | null;
  affordablePercentValue: string | null;
  byTenure: Record<Tenure, TenureTotal>;
}

export interface StatusTotals {
  status: SchemeStatus;
  schemeCount: number;
  totalHomes: number;
  totalGdv: string;
  byTenure: Record<Tenure, TenureTotal>;
}

export interface SchemeList {
  items: SchemeSummary[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  summary: { schemeCount: number; totals: Totals; byStatus: StatusTotals[] };
}

export interface SchemeDetailsInput {
  name: string;
  addressLine1: string;
  addressLine2: string | null;
  town: string | null;
  postcode: string;
  tenures: Record<Tenure, { homes: number; averageValue: string }>;
}

export async function listSchemes(statuses: SchemeStatus[], page: number): Promise<SchemeList> {
  const query = new URLSearchParams();
  statuses.forEach((status) => query.append('status', status));
  query.set('page', String(page));
  const { data } = await apiFetch<SchemeList>(`/api/v1/schemes?${query.toString()}`);
  return data;
}

export async function getScheme(id: string): Promise<Scheme> {
  const { data } = await apiFetch<Scheme>(`/api/v1/schemes/${encodeURIComponent(id)}`);
  return data;
}

export async function createScheme(input: SchemeDetailsInput): Promise<Scheme> {
  const { data } = await apiFetch<Scheme>('/api/v1/schemes', { method: 'POST', body: JSON.stringify(input) });
  return data;
}

export async function updateScheme(id: string, input: SchemeDetailsInput, version: number): Promise<Scheme> {
  const { data } = await apiFetch<Scheme>(`/api/v1/schemes/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify({ ...input, version }),
  });
  return data;
}

/** Changes the status (FSD §10.5). To resume a scheme on hold, send the status it came from. */
export async function changeStatus(id: string, toStatus: SchemeStatus, comment: string, version: number): Promise<Scheme> {
  const { data } = await apiFetch<Scheme>(`/api/v1/schemes/${encodeURIComponent(id)}/status`, {
    method: 'POST',
    body: JSON.stringify({ toStatus, comment: comment.trim() || null, version }),
  });
  return data;
}

export async function deleteScheme(id: string, version: number): Promise<void> {
  await apiFetch<void>(`/api/v1/schemes/${encodeURIComponent(id)}?version=${version}`, { method: 'DELETE' });
}
