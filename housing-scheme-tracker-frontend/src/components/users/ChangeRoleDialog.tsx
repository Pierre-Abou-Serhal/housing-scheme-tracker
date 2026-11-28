import { useState } from 'react';
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  FormControlLabel,
  FormLabel,
  Radio,
  RadioGroup,
  Stack,
} from '@mui/material';
import { useNotify } from '../shared/Notifications';
import { useChangeRole } from '../../hooks/useUsers';
import { roleLabels, type Role } from '../../services/authService';
import type { User } from '../../services/userService';
import { errorMessage, roleChangedMessage } from '../../utils/messages';
import { roleDescriptions } from './roleDescriptions';

/** Change role (FSD D-04). Refused with M-15 if it would leave the organisation without an Admin. */
export default function ChangeRoleDialog({ user, open, onClose }: { user: User; open: boolean; onClose: () => void }) {
  const notify = useNotify();
  const changeRole = useChangeRole();
  const [role, setRole] = useState<Role>(user.role);
  const [error, setError] = useState<string | null>(null);

  function close() {
    setRole(user.role);
    setError(null);
    onClose();
  }

  async function confirm() {
    setError(null);
    try {
      await changeRole.mutateAsync({ id: user.id, role });
      notify(roleChangedMessage(user.name, roleLabels[role]));
      close();
    } catch (caught) {
      setError(errorMessage(caught));
    }
  }

  return (
    <Dialog open={open} onClose={close} fullWidth maxWidth="sm" aria-labelledby="change-role-title">
      <DialogTitle id="change-role-title">Change role for {user.name}</DialogTitle>
      <DialogContent>
        <Stack spacing={2}>
          {error && <Alert severity="error">{error}</Alert>}
          <FormControl>
            <FormLabel id="change-role-label">Role</FormLabel>
            <RadioGroup aria-labelledby="change-role-label" value={role} onChange={(event) => setRole(event.target.value as Role)}>
              {(Object.keys(roleLabels) as Role[]).map((value) => (
                <FormControlLabel key={value} value={value} control={<Radio />} label={`${roleLabels[value]} — ${roleDescriptions[value]}`} />
              ))}
            </RadioGroup>
          </FormControl>
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button variant="outlined" color="secondary" onClick={close}>
          Cancel
        </Button>
        <Button variant="contained" onClick={confirm} disabled={role === user.role || changeRole.isPending}>
          {changeRole.isPending ? 'Saving…' : 'Change role'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
