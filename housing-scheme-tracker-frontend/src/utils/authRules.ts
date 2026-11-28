export const PASSWORD_MIN_LENGTH = 12;
export const PASSWORD_MAX_LENGTH = 128;

/** Checks the FSD §4.6 password rules in the browser; the API checks them again. */
export function passwordProblem(password: string, email: string): string | null {
  if (password.length < PASSWORD_MIN_LENGTH || password.length > PASSWORD_MAX_LENGTH) {
    return `Your password must be between ${PASSWORD_MIN_LENGTH} and ${PASSWORD_MAX_LENGTH} characters.`;
  }
  if (email && password.trim().toLowerCase() === email.toLowerCase()) {
    return 'Your password must not be your email address.';
  }
  return null;
}

/**
 * Where to go after signing in. Only paths on this site are followed, never another site
 * ("//evil.example" or "https://…"), and never back to the sign-in page itself.
 */
export function safeReturnUrl(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') && !value.startsWith('/\\') && !value.startsWith('/sign-in')
    ? value
    : '/';
}
