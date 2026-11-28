import { describe, expect, it } from 'vitest';
import { ApiError, fileNameFrom } from '../services/apiClient';
import { errorMessage, roleChangedMessage, userRestoredMessage } from './messages';

describe('errorMessage', () => {
  it("shows the API's own message for expected errors", () => {
    const error = new ApiError(422, 'LAST_ADMIN', 'Your organisation must have at least one Admin.', 'trace-1');
    expect(errorMessage(error)).toBe('Your organisation must have at least one Admin.');
  });

  it('shows M-19 with the reference for unexpected errors', () => {
    const error = new ApiError(500, 'INTERNAL_ERROR', 'Boom', '00-abc-01');
    expect(errorMessage(error)).toBe(
      'Something went wrong. Please try again. If the problem continues, contact support and quote reference 00-abc-01.',
    );
  });

  it('shows M-19 without a reference when the server could not be reached', () => {
    expect(errorMessage(new ApiError(0, 'NETWORK_ERROR', 'x', null))).toMatch(/quote reference\.$/);
  });
});

describe('user messages', () => {
  it('match the FSD wording', () => {
    expect(roleChangedMessage('Jo Bloggs', 'Editor')).toBe("Jo Bloggs's role has been changed to Editor.");
    expect(userRestoredMessage('Jo Bloggs', 'Viewer')).toBe('Jo Bloggs has been restored as Viewer.');
  });
});

describe('fileNameFrom', () => {
  it('reads the file name the server chose', () => {
    expect(fileNameFrom('attachment; filename=acme-homes_pipeline_2026-11-27.csv')).toBe('acme-homes_pipeline_2026-11-27.csv');
    expect(fileNameFrom('attachment; filename="a b.csv"; filename*=UTF-8\'\'a%20b%C3%A9.csv')).toBe('a bé.csv');
    expect(fileNameFrom(null)).toBeNull();
  });
});
