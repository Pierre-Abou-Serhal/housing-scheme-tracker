import { describe, expect, it } from 'vitest';
import { ApiError } from '../services/apiClient';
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
