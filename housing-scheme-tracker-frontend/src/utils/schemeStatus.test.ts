import { describe, expect, it } from 'vitest';
import { isDefaultFilter, moveLabel, statusesFromQuery } from './schemeStatus';

describe('moveLabel', () => {
  it('uses the FSD D-01 wording', () => {
    expect(moveLabel('APPRAISAL', 'PLANNING', null)).toBe('Move forward to Planning');
    expect(moveLabel('PLANNING', 'APPRAISAL', null)).toBe('Move back to Appraisal');
    expect(moveLabel('ON_SITE', 'PLANNING', null)).toBe('Move back to Planning');
    expect(moveLabel('PLANNING', 'ON_HOLD', null)).toBe('Put on hold');
    expect(moveLabel('ON_HOLD', 'PLANNING', 'PLANNING')).toBe('Resume (back to Planning)');
    expect(moveLabel('ON_SITE', 'COMPLETE', null)).toBe('Mark as Complete');
    expect(moveLabel('APPRAISAL', 'DROPPED', null)).toBe('Drop scheme');
  });
});

describe('status filter', () => {
  it('defaults to the active statuses and keeps lifecycle order', () => {
    expect(statusesFromQuery([])).toEqual(['APPRAISAL', 'PLANNING', 'ON_SITE', 'ON_HOLD']);
    expect(statusesFromQuery(['DROPPED', 'NONSENSE', 'APPRAISAL'])).toEqual(['APPRAISAL', 'DROPPED']);
    expect(isDefaultFilter(['ON_HOLD', 'APPRAISAL', 'PLANNING', 'ON_SITE'])).toBe(true);
    expect(isDefaultFilter(['APPRAISAL'])).toBe(false);
  });
});
