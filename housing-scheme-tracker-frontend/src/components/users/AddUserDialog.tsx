import { useState, type FormEvent } from 'react';
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  FormControlLabel,
  FormHelperText,
  FormLabel,
  Radio,
  RadioGroup,
  Stack,
  TextField,
} from '@mui/material';
import TemporaryPasswordPanel from '../shared/TemporaryPasswordPanel';
import { useNotify } from '../shared/Notifications';
import { useAddUser } from '../../hooks/useUsers';
import { ApiError } from '../../services/apiClient';
import { roleLabels, type Role } from '../../services/authService';
import type { TemporaryPassword } from '../../services/userService';
import { errorMessage, userAddedMessage } from '../../utils/messages';
import { roleDescriptions } from './roleDescriptions';

/** Add user (FSD D-03, §6.4): name, email and role, then the temporary password shown once. */
export default function AddUserDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const notify = useNotify();
  const addUser = useAddUser();
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [role, setRole] = useState<Role | ''>('');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [error, setError] = useState<string | null>(null);
  const [issued, setIssued] = useState<TemporaryPassword | null>(null);

  function close() {
    setName('');
    setEmail('');
    setRole('');
    setErrors({});
    setError(null);
    setIssued(null);
    onClose();
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    const found: Record<string, string> = {};
    if (!name.trim()) found.name = "Enter the user's name.";
    if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email.trim())) found.email = 'Enter a valid email address.';
    if (!role) found.role = 'Choose a role.';
    setErrors(found);
    setError(null);
    if (Object.keys(found).length > 0 || !role) {
      return;
    }

    try {
      const result = await addUser.mutateAsync({ name: name.trim(), email: email.trim(), role });
      notify(userAddedMessage(result.user.name));
      setIssued(result);
    } catch (caught) {
      if (caught instanceof ApiError && caught.fields.length > 0) {
        setErrors(Object.fromEntries(caught.fields.map((field) => [field.field, field.message])));
      } else {
        setError(errorMessage(caught));
      }
    }
  }

  return (
    <Dialog open={open} onClose={issued ? undefined : close} fullWidth maxWidth="sm" aria-labelledby="add-user-title">
      <DialogTitle id="add-user-title">{issued ? 'Temporary password' : 'Add user'}</DialogTitle>
      {issued ? (
        <>
          <DialogContent>
            <TemporaryPasswordPanel issued={issued} />
          </DialogContent>
          <DialogActions sx={{ px: 3, pb: 2 }}>
            <Button variant="contained" onClick={close}>
              Done
            </Button>
          </DialogActions>
        </>
      ) : (
        <form noValidate onSubmit={submit}>
          <DialogContent>
            <Stack spacing={2.5}>
              {error && <Alert severity="error">{error}</Alert>}
              <TextField
                label="Name"
                required
                autoFocus
                fullWidth
                value={name}
                onChange={(event) => setName(event.target.value)}
                error={!!errors.name}
                helperText={errors.name}
              />
              <TextField
                label="Email"
                type="email"
                required
                fullWidth
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                error={!!errors.email}
                helperText={errors.email}
              />
              <FormControl error={!!errors.role}>
                <FormLabel id="add-user-role">Role</FormLabel>
                <RadioGroup aria-labelledby="add-user-role" value={role} onChange={(event) => setRole(event.target.value as Role)}>
                  {(Object.keys(roleLabels) as Role[]).map((value) => (
                    <FormControlLabel
                      key={value}
                      value={value}
                      control={<Radio />}
                      label={`${roleLabels[value]} — ${roleDescriptions[value]}`}
                    />
                  ))}
                </RadioGroup>
                {errors.role && <FormHelperText>{errors.role}</FormHelperText>}
              </FormControl>
            </Stack>
          </DialogContent>
          <DialogActions sx={{ px: 3, pb: 2 }}>
            <Button variant="outlined" color="secondary" onClick={close}>
              Cancel
            </Button>
            <Button type="submit" variant="contained" disabled={addUser.isPending}>
              {addUser.isPending ? 'Adding…' : 'Add user'}
            </Button>
          </DialogActions>
        </form>
      )}
    </Dialog>
  );
}
