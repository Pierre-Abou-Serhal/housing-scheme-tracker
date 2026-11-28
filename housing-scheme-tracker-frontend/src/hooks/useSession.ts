import { useQuery, useQueryClient } from '@tanstack/react-query';
import { getSession, type Role, type Session } from '../services/authService';

export const SESSION_QUERY_KEY = ['session'] as const;

/** The signed-in user's session, or null when signed out. Loaded once, then kept up to date. */
export function useSession() {
  return useQuery({
    queryKey: SESSION_QUERY_KEY,
    queryFn: getSession,
    staleTime: Infinity,
    retry: false,
  });
}

/** Replace or clear the cached session after sign-in, sign-out or a password change. */
export function useSetSession() {
  const queryClient = useQueryClient();
  return (session: Session | null) => queryClient.setQueryData(SESSION_QUERY_KEY, session);
}

/** Whether the role is one of the allowed roles (FSD §9). */
export function hasRole(session: Session | null | undefined, ...roles: Role[]): boolean {
  return !!session && roles.includes(session.user.role);
}
