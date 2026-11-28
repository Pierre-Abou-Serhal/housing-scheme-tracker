import type { components } from './api.generated';
import { apiFetch } from './apiClient';
import type { Role } from './authService';

export type UserState = components['schemas']['UserState'];

export interface User {
  id: string;
  name: string;
  email: string;
  role: Role;
  state: UserState;
  createdAt: string;
}

/** A temporary password, shown once (FSD §5.9). */
export interface TemporaryPassword {
  user: User;
  temporaryPassword: string;
  temporaryPasswordExpiresAt: string;
}

export async function listUsers(includeRemoved: boolean): Promise<User[]> {
  const { data } = await apiFetch<{ items: User[] }>(`/api/v1/users?includeRemoved=${includeRemoved}`);
  return data.items;
}

export async function addUser(name: string, email: string, role: Role): Promise<TemporaryPassword> {
  const { data } = await apiFetch<TemporaryPassword>('/api/v1/users', {
    method: 'POST',
    body: JSON.stringify({ name, email, role }),
  });
  return data;
}

export async function changeRole(id: string, role: Role): Promise<User> {
  const { data } = await apiFetch<User>(`/api/v1/users/${encodeURIComponent(id)}`, {
    method: 'PATCH',
    body: JSON.stringify({ role }),
  });
  return data;
}

export async function removeUser(id: string): Promise<void> {
  await apiFetch<void>(`/api/v1/users/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export async function resetPassword(id: string): Promise<TemporaryPassword> {
  const { data } = await apiFetch<TemporaryPassword>(`/api/v1/users/${encodeURIComponent(id)}/reset-password`, {
    method: 'POST',
  });
  return data;
}

export async function restoreUser(id: string): Promise<TemporaryPassword> {
  const { data } = await apiFetch<TemporaryPassword>(`/api/v1/users/${encodeURIComponent(id)}/restore`, { method: 'POST' });
  return data;
}
