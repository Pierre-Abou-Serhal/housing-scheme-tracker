import ConfirmUserActionDialog from './ConfirmUserActionDialog';
import { useRemoveUser } from '../../hooks/useUsers';
import type { User } from '../../services/userService';
import { userRemovedMessage } from '../../utils/messages';

/** Remove user (FSD D-06). Refused with M-15 if they are the last Admin. */
export default function RemoveUserDialog({ user, open, onClose }: { user: User; open: boolean; onClose: () => void }) {
  const remove = useRemoveUser();
  return (
    <ConfirmUserActionDialog
      open={open}
      onClose={onClose}
      title="Remove user"
      description={`Remove ${user.name}? They will no longer be able to sign in. Their name will stay in the history. You can restore them later.`}
      confirmLabel="Remove user"
      danger
      action={() => remove.mutateAsync(user.id)}
      successMessage={userRemovedMessage(user.name)}
    />
  );
}
