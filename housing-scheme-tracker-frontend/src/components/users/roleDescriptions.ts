import type { Role } from '../../services/authService';

/** What each role may do (BRD §5.1), shown when choosing a role. */
export const roleDescriptions: Record<Role, string> = {
  ADMIN: 'Everything, including managing users and deleting schemes.',
  EDITOR: 'Create and edit schemes and change their status.',
  VIEWER: 'Read-only: view schemes, the pipeline and the dashboard.',
};
