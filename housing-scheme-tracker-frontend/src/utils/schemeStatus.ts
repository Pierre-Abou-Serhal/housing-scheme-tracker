import type { components } from '../services/api.generated';
/** Status codes, from the API's own types (api.generated.ts), so the two cannot drift apart. */
export type SchemeStatus = components['schemas']['SchemeStatus'];

/** All statuses in lifecycle order (FSD §3.6). */
export const allStatuses: SchemeStatus[] = ['APPRAISAL', 'PLANNING', 'ON_SITE', 'ON_HOLD', 'COMPLETE', 'DROPPED'];

/** Shown by default in the pipeline and on the dashboard (FSD §3.6, BRD FR-4.5). */
export const activeStatuses: SchemeStatus[] = ['APPRAISAL', 'PLANNING', 'ON_SITE', 'ON_HOLD'];

export const statusLabels: Record<SchemeStatus, string> = {
  APPRAISAL: 'Appraisal',
  PLANNING: 'Planning',
  ON_SITE: 'On site',
  ON_HOLD: 'On hold',
  COMPLETE: 'Complete',
  DROPPED: 'Dropped',
};

export function isStatus(value: string): value is SchemeStatus {
  return (allStatuses as string[]).includes(value);
}

/** The status filter from the page address, in lifecycle order; the active statuses when none are set. */
export function statusesFromQuery(values: string[]): SchemeStatus[] {
  const chosen = allStatuses.filter((status) => values.includes(status));
  return chosen.length > 0 ? chosen : activeStatuses;
}

/** Whether the filter is the default one (so the address can leave it out). */
export function isDefaultFilter(statuses: SchemeStatus[]): boolean {
  return statuses.length === activeStatuses.length && activeStatuses.every((status) => statuses.includes(status));
}

const stages: SchemeStatus[] = ['APPRAISAL', 'PLANNING', 'ON_SITE', 'COMPLETE'];

/** The wording of each status move in the Change status dialog (FSD D-01). */
export function moveLabel(from: SchemeStatus, to: SchemeStatus, onHoldFrom: SchemeStatus | null): string {
  if (from === 'ON_HOLD' && to === onHoldFrom) {
    return `Resume (back to ${statusLabels[to]})`;
  }
  switch (to) {
    case 'ON_HOLD':
      return 'Put on hold';
    case 'DROPPED':
      return 'Drop scheme';
    case 'COMPLETE':
      return 'Mark as Complete';
    default:
      return stages.indexOf(to) > stages.indexOf(from)
        ? `Move forward to ${statusLabels[to]}`
        : `Move back to ${statusLabels[to]}`;
  }
}
