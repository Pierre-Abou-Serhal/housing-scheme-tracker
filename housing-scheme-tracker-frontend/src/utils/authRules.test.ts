import { describe, expect, it } from 'vitest';
import { passwordProblem, safeReturnUrl } from './authRules';

describe('passwordProblem', () => {
  it('accepts 12 to 128 characters, including spaces', () => {
    expect(passwordProblem('a b c d e f g', 'sam@x.test')).toBeNull();
    expect(passwordProblem('x'.repeat(128), 'sam@x.test')).toBeNull();
  });

  it('rejects passwords that are too short or too long', () => {
    expect(passwordProblem('x'.repeat(11), 'sam@x.test')).toMatch(/between 12 and 128/);
    expect(passwordProblem('x'.repeat(129), 'sam@x.test')).toMatch(/between 12 and 128/);
  });

  it('rejects the email address as a password, ignoring case', () => {
    expect(passwordProblem('Sam.Patel@Acme.test', 'sam.patel@acme.test')).toMatch(/email address/);
  });
});

describe('safeReturnUrl', () => {
  it('keeps paths on this site', () => {
    expect(safeReturnUrl('/schemes?status=PLANNING')).toBe('/schemes?status=PLANNING');
  });

  it('never sends the user to another site or back to sign-in', () => {
    expect(safeReturnUrl('https://evil.example')).toBe('/');
    expect(safeReturnUrl('//evil.example')).toBe('/');
    expect(safeReturnUrl('/\\evil.example')).toBe('/');
    expect(safeReturnUrl('/sign-in?returnUrl=/x')).toBe('/');
    expect(safeReturnUrl(null)).toBe('/');
  });
});
