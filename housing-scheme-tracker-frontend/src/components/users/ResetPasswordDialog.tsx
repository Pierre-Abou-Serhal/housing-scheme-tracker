import ConfirmUserActionDialog from './ConfirmUserActionDialog';
import { useResetPassword } from '../../hooks/useUsers';
import type { User } from '../../services/userService';

/** Reset password (FSD D-05, §6.6). */
export default function ResetPasswordDialog({ user, open, onClose }: { user: User; open: boolean; onClose: () => void }) {
  const reset = useResetPassword();
  return (
    <ConfirmUserActionDialog
      open={open}
      onClose={onClose}
      title="Reset password"
      description={`Reset the password for ${user.name}? They will be signed out everywhere and must sign in with a new temporary password.`}
      confirmLabel="Reset password"
      action={() => reset.mutateAsync(user.id)}
      successMessage={`A new temporary password has been issued for ${user.name}.`}
    />
  );
}
