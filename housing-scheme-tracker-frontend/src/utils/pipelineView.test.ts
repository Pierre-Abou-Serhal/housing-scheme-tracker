import { describe, expect, it } from 'vitest';
import { isFiltered, nextSort, viewFromParams, viewToApiQuery, viewToParams } from './pipelineView';

describe('pipeline view in the page address', () => {
  it('uses the defaults when the address is empty or not recognised', () => {
    expect(viewFromParams(new URLSearchParams('sort=size&order=up&page=-3'))).toEqual({
      q: '',
      statuses: ['APPRAISAL', 'PLANNING', 'ON_SITE', 'ON_HOLD'],
      sort: 'updatedAt',
      order: 'desc',
      page: 1,
    });
  });

  it('round-trips a view, leaving defaults out of the address', () => {
    const params = new URLSearchParams('q=leeds&status=COMPLETE&status=DROPPED&sort=totalGdv&order=asc&page=3');
    const view = viewFromParams(params);
    expect(view).toEqual({ q: 'leeds', statuses: ['COMPLETE', 'DROPPED'], sort: 'totalGdv', order: 'asc', page: 3 });
    expect(viewToParams(view).toString()).toBe(params.toString());
    expect(viewToParams({ ...view, q: '  ', statuses: ['APPRAISAL', 'PLANNING', 'ON_SITE', 'ON_HOLD'], sort: 'updatedAt', order: 'desc', page: 1 }).toString()).toBe('');
  });

  it('sends everything to the API, and no page for the export', () => {
    const view = viewFromParams(new URLSearchParams('q=%20ls1%20&page=2'));
    expect(viewToApiQuery(view).toString()).toBe(
      'q=ls1&status=APPRAISAL&status=PLANNING&status=ON_SITE&status=ON_HOLD&sort=updatedAt&order=desc&page=2',
    );
    expect(viewToApiQuery(view, false).has('page')).toBe(false);
  });

  it('offers Reset filters only when the search or filter changed', () => {
    expect(isFiltered(viewFromParams(new URLSearchParams('sort=name')))).toBe(false);
    expect(isFiltered(viewFromParams(new URLSearchParams('q=mill')))).toBe(true);
    expect(isFiltered(viewFromParams(new URLSearchParams('status=COMPLETE')))).toBe(true);
  });
});

describe('nextSort', () => {
  const view = viewFromParams(new URLSearchParams());

  it('flips the order of the current column', () => {
    expect(nextSort(view, 'updatedAt')).toEqual({ sort: 'updatedAt', order: 'asc' });
  });

  it('starts names A to Z and figures highest first', () => {
    expect(nextSort(view, 'name')).toEqual({ sort: 'name', order: 'asc' });
    expect(nextSort(view, 'totalGdv')).toEqual({ sort: 'totalGdv', order: 'desc' });
  });
});
