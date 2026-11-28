import type { ReactNode } from 'react';
import { Alert } from '@mui/material';
import { hasRole, useSession } from '../../hooks/useSession';
import type { Role } from '../../services/authService';
import { messages } from '../../utils/messages';

/**
 * Shows a page only to the given roles (FSD §9). Others see message M-18. The API checks the role
 * again, so this is for clarity, not security.
 */
export default function RequireRole({ roles, children }: { roles: Role[]; children: ReactNode }) {
  const { data: session } = useSession();
  return hasRole(session, ...roles) ? <>{children}</> : <Alert severity="info">{messages.M18_noPermission}</Alert>;
}
