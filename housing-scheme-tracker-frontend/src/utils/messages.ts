/** User messages from FSD §8. Keep the wording identical to the FSD. */
export const messages = {
  M01_invalidCredentials: 'Email or password is incorrect.',
  M02_accountLocked: 'Too many failed attempts. Try again in 15 minutes, or ask an Admin to reset your password.',
  M03_temporaryPasswordExpired: 'Your temporary password has expired. Ask an Admin to reset your password.',
  M04_sessionEnded: 'Your session has ended. Sign in again to continue.',
  M05_currentPasswordIncorrect: 'Your current password is incorrect.',
  M06_passwordsDoNotMatch: 'The passwords do not match.',
  M07_passwordChanged: 'Your password has been changed.',
  M08_schemeCreated: 'Scheme created.',
  M09_changesSaved: 'Changes saved.',
  M12_versionConflict:
    'Someone else has changed this scheme since you opened it. Reload to see the latest version. Your changes have not been saved.',
  M18_noPermission: 'You do not have permission to do this.',
  M19_unexpected: 'Something went wrong. Please try again. If the problem continues, contact support and quote reference',
  tooManyRequests: 'Too many attempts. Wait a minute and try again.',
} as const;

/** The sign-in error message for an API error code (FSD §4.6). */
export function signInMessage(code: string): string {
  switch (code) {
    case 'INVALID_CREDENTIALS':
      return messages.M01_invalidCredentials;
    case 'ACCOUNT_LOCKED':
      return messages.M02_accountLocked;
    case 'TEMPORARY_PASSWORD_EXPIRED':
      return messages.M03_temporaryPasswordExpired;
    case 'TOO_MANY_REQUESTS':
      return messages.tooManyRequests;
    default:
      return messages.M19_unexpected;
  }
}

/** M-10: status changed (FSD §8). */
export function statusChangedMessage(statusLabel: string): string {
  return `Status changed to ${statusLabel}.`;
}

/** M-11: scheme deleted (FSD §8). */
export function schemeDeletedMessage(name: string): string {
  return `${name} has been deleted.`;
}
