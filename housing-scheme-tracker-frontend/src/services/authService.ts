import type { components } from './api.generated';
import { ApiError, apiFetch, setCsrfToken } from './apiClient';

/** Role codes, from the API's own types (api.generated.ts). */
export type Role = components['schemas']['Role'];

export interface Session {
  user: {
    id: string;
    name: string;
    email: string;
    role: Role;
    mustChangePassword: boolean;
  };
  organisation: { id: string; name: string };
  csrfToken: string;
}

export const roleLabels: Record<Role, string> = {
  ADMIN: 'Admin',
  EDITOR: 'Editor',
  VIEWER: 'Viewer',
};

/** Signs in (FSD §10.4). Throws ApiError with INVALID_CREDENTIALS, ACCOUNT_LOCKED, … */
export async function signIn(email: string, password: string): Promise<Session> {
  const { data } = await apiFetch<Session>('/api/v1/auth/sign-in', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  });
  setCsrfToken(data.csrfToken);
  return data;
}

/** The current session, or null when the user is not signed in. */
export async function getSession(): Promise<Session | null> {
  try {
    const { data } = await apiFetch<Session>('/api/v1/auth/me');
    setCsrfToken(data.csrfToken);
    return data;
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      setCsrfToken(null);
      return null;
    }
    throw error;
  }
}

export async function signOut(): Promise<void> {
  try {
    await apiFetch<void>('/api/v1/auth/sign-out', { method: 'POST' });
  } finally {
    setCsrfToken(null);
  }
}

/**
 * Changes the signed-in user's password (FSD §10.4). `currentPassword` may be left out only while a
 * temporary password must be replaced.
 */
export async function changePassword(newPassword: string, currentPassword?: string): Promise<void> {
  await apiFetch<void>('/api/v1/auth/change-password', {
    method: 'POST',
    body: JSON.stringify({ currentPassword, newPassword }),
  });
}
