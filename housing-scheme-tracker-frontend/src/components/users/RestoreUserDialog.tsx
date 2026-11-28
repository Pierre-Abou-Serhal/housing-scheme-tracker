import ConfirmUserActionDialog from './ConfirmUserActionDialog';
import { useRestoreUser } from '../../hooks/useUsers';
import { roleLabels } from '../../services/authService';
import type { User } from '../../services/userService';
import { userRestoredMessage } from '../../utils/messages';

/** Restore user (FSD D-07, §6.8): back with their previous role and a new temporary password. */
export default function RestoreUserDialog({ user, open, onClose }: { user: User; open: boolean; onClose: () => void }) {
  const restore = useRestoreUser();
  const role = roleLabels[user.role];
  return (
    <ConfirmUserActionDialog
      open={open}
      onClose={onClose}
      title="Restore user"
      description={`Restore ${user.name} as ${role}? They will need a new temporary password to sign in.`}
      confirmLabel="Restore user"
      action={() => restore.mutateAsync(user.id)}
      successMessage={userRestoredMessage(user.name, role)}
    />
  );
}
