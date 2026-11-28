export type SchemeStatus = 'APPRAISAL' | 'PLANNING' | 'ON_SITE' | 'ON_HOLD' | 'COMPLETE' | 'DROPPED';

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
