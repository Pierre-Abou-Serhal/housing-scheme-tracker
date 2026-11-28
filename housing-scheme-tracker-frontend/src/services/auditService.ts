import type { components } from './api.generated';
import { apiFetch } from './apiClient';
import type { Metrics, TenureFigures } from './schemeService';
import type { SchemeStatus } from '../utils/schemeStatus';
import type { Tenure } from '../utils/schemeMetrics';

// Shapes of FSD §10.5 (scheme history) and §10.8 (audit).

/** Audit action codes, from the API's own types (api.generated.ts). */
export type AuditAction = components['schemas']['AuditAction'];

export interface AuditChange {
  field: string;
  oldValue: string | null;
  newValue: string | null;
}

/** One recorded change (FSD §3.7). The actor's id is null for the platform operator. */
export interface AuditEvent {
  id: string;
  occurredAt: string;
  actor: { id: string | null; name: string };
  entityType: components['schemas']['AuditEntityType'];
  entityId: string;
  entityLabel: string;
  action: AuditAction;
  changes: AuditChange[];
  comment: string | null;
}

export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface DeletedScheme {
  schemeId: string;
  name: string;
  deletedAt: string;
  deletedBy: { id: string | null; name: string };
}

export interface DeletedSchemeDetail {
  schemeId: string;
  deletedAt: string;
  deletedBy: { id: string | null; name: string };
  lastKnown: {
    name: string;
    addressLine1: string | null;
    addressLine2: string | null;
    town: string | null;
    postcode: string | null;
    status: SchemeStatus | null;
    tenures: Record<Tenure, TenureFigures>;
    metrics: Metrics;
  };
  history: AuditEvent[];
}

/** Entries are shown 25 at a time with Load more (FSD §5.5, §5.10). */
export const historyPageSize = 25;

export async function getSchemeHistory(schemeId: string, page: number): Promise<Page<AuditEvent>> {
  const { data } = await apiFetch<Page<AuditEvent>>(
    `/api/v1/schemes/${encodeURIComponent(schemeId)}/history?page=${page}&pageSize=${historyPageSize}`,
  );
  return data;
}

export async function listDeletedSchemes(page: number): Promise<Page<DeletedScheme>> {
  const { data } = await apiFetch<Page<DeletedScheme>>(`/api/v1/audit/deleted-schemes?page=${page}&pageSize=${historyPageSize}`);
  return data;
}

export async function getDeletedScheme(schemeId: string): Promise<DeletedSchemeDetail> {
  const { data } = await apiFetch<DeletedSchemeDetail>(`/api/v1/audit/deleted-schemes/${encodeURIComponent(schemeId)}`);
  return data;
}

export async function listUserActivity(page: number): Promise<Page<AuditEvent>> {
  const { data } = await apiFetch<Page<AuditEvent>>(`/api/v1/audit/users?page=${page}&pageSize=${historyPageSize}`);
  return data;
}
