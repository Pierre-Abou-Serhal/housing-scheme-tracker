import { isDefaultFilter, statusesFromQuery, type SchemeStatus } from './schemeStatus';

// What the Pipeline shows (FSD §5.4): search, status filter, sort and page. It lives in the page address,
// so a view can be bookmarked or shared and the browser Back button works. Defaults are left out of the
// address to keep it short.

export type SchemeSort = 'name' | 'status' | 'totalHomes' | 'affordablePercentHomes' | 'totalGdv' | 'updatedAt';
export type SortOrder = 'asc' | 'desc';

export interface PipelineView {
  q: string;
  statuses: SchemeStatus[];
  sort: SchemeSort;
  order: SortOrder;
  page: number;
}

export const sortLabels: Record<SchemeSort, string> = {
  name: 'Name',
  status: 'Status',
  totalHomes: 'Total homes',
  affordablePercentHomes: 'Affordable % (homes)',
  totalGdv: 'Total GDV',
  updatedAt: 'Last updated',
};

export const defaultSort: SchemeSort = 'updatedAt';
export const defaultOrder: SortOrder = 'desc';

function isSort(value: string | null): value is SchemeSort {
  return value !== null && value in sortLabels;
}

/** Reads the view from the page address. Anything not recognised falls back to the default. */
export function viewFromParams(params: URLSearchParams): PipelineView {
  const sort = params.get('sort');
  return {
    q: params.get('q') ?? '',
    statuses: statusesFromQuery(params.getAll('status')),
    sort: isSort(sort) ? sort : defaultSort,
    order: params.get('order') === 'asc' ? 'asc' : defaultOrder,
    page: Math.max(1, Math.floor(Number(params.get('page'))) || 1),
  };
}

/** The page address for a view, leaving out default values. */
export function viewToParams(view: PipelineView): URLSearchParams {
  const params = new URLSearchParams();
  const q = view.q.trim();
  if (q) params.set('q', q);
  if (view.statuses.length > 0 && !isDefaultFilter(view.statuses)) {
    view.statuses.forEach((status) => params.append('status', status));
  }
  if (view.sort !== defaultSort) params.set('sort', view.sort);
  if (view.order !== defaultOrder) params.set('order', view.order);
  if (view.page > 1) params.set('page', String(view.page));
  return params;
}

/** The API query for the list, or for the export (which ignores paging). */
export function viewToApiQuery(view: PipelineView, withPage = true): URLSearchParams {
  const params = new URLSearchParams();
  const q = view.q.trim();
  if (q) params.set('q', q);
  view.statuses.forEach((status) => params.append('status', status));
  params.set('sort', view.sort);
  params.set('order', view.order);
  if (withPage) params.set('page', String(view.page));
  return params;
}

/** Whether the search or filter differ from the defaults (so Reset filters is offered). */
export function isFiltered(view: PipelineView): boolean {
  return view.q.trim() !== '' || !isDefaultFilter(view.statuses);
}

/**
 * The next sort after a column header is clicked: the same column flips its order; a new column starts
 * A to Z for name and status, and highest first for figures and dates.
 */
export function nextSort(view: PipelineView, column: SchemeSort): Pick<PipelineView, 'sort' | 'order'> {
  if (view.sort === column) {
    return { sort: column, order: view.order === 'asc' ? 'desc' : 'asc' };
  }
  return { sort: column, order: column === 'name' || column === 'status' ? 'asc' : 'desc' };
}
