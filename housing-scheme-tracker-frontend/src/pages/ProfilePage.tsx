import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router';
import { Alert, Box, Button, Card, CardContent, Divider, Stack, Typography } from '@mui/material';
import { useNotify } from '../components/shared/Notifications';
import PasswordField from '../components/shared/PasswordField';
import { useSession, useSetSession } from '../hooks/useSession';
import { ApiError } from '../services/apiClient';
import { changePassword, roleLabels, signOut } from '../services/authService';
import { PASSWORD_MAX_LENGTH, PASSWORD_MIN_LENGTH, passwordProblem } from '../utils/authRules';
import { errorMessage, messages } from '../utils/messages';

/**
 * My profile (FSD S-09): the user's details, read-only, and changing their own password with their
 * current one (BRD FR-1.2b). Their other sessions end; this one carries on.
 */
export default function ProfilePage() {
  const navigate = useNavigate();
  const notify = useNotify();
  const { data: session } = useSession();
  const setSession = useSetSession();

  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirm, setConfirm] = useState('');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  if (!session) {
    return null;
  }

  const details: [string, string][] = [
    ['Name', session.user.name],
    ['Email', session.user.email],
    ['Role', roleLabels[session.user.role]],
    ['Organisation', session.organisation.name],
  ];

  async function submit(event: FormEvent) {
    event.preventDefault();
    const found: Record<string, string> = {};
    if (!current) found.currentPassword = 'Enter your current password.';
    const problem = passwordProblem(next, session?.user.email ?? '');
    if (problem) found.newPassword = problem;
    if (confirm !== next) found.confirm = messages.M06_passwordsDoNotMatch;
    setErrors(found);
    setError(null);
    if (Object.keys(found).length > 0) {
      return;
    }

    setBusy(true);
    try {
      await changePassword(next, current);
      setCurrent('');
      setNext('');
      setConfirm('');
      notify(messages.M07_passwordChanged);
    } catch (caught) {
      if (caught instanceof ApiError && caught.fields.length > 0) {
        setErrors(Object.fromEntries(caught.fields.map((field) => [field.field, field.message])));
      } else {
        setError(errorMessage(caught));
      }
    } finally {
      setBusy(false);
    }
  }

  async function onSignOut() {
    await signOut().catch(() => undefined);
    setSession(null);
    navigate('/sign-in', { replace: true });
  }

  return (
    <Stack spacing={3} sx={{ maxWidth: 720 }}>
      <Typography variant="h1">My profile</Typography>

      <Card>
        <CardContent sx={{ p: 3 }}>
          <Box component="dl" sx={{ m: 0, display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '160px 1fr' }, rowGap: 1.5 }}>
            {details.map(([label, value]) => (
              <Box key={label} sx={{ display: 'contents' }}>
                <Typography component="dt" variant="body2" color="text.secondary">
                  {label}
                </Typography>
                <Typography component="dd" variant="body1" sx={{ m: 0, overflowWrap: 'anywhere' }}>
                  {value}
                </Typography>
              </Box>
            ))}
          </Box>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
            Only an Admin can change your role.
          </Typography>
        </CardContent>
      </Card>

      <Card>
        <CardContent sx={{ p: 3 }}>
          <Typography variant="h2" sx={{ mb: 2 }}>
            Change password
          </Typography>
          <Stack component="form" spacing={2.5} noValidate onSubmit={submit}>
            {error && <Alert severity="error">{error}</Alert>}
            <PasswordField
              label="Current password"
              autoComplete="current-password"
              required
              fullWidth
              value={current}
              onChange={(event) => setCurrent(event.target.value)}
              error={!!errors.currentPassword}
              helperText={errors.currentPassword}
            />
            <PasswordField
              label="New password"
              autoComplete="new-password"
              required
              fullWidth
              value={next}
              onChange={(event) => setNext(event.target.value)}
              error={!!errors.newPassword}
              helperText={errors.newPassword ?? `Between ${PASSWORD_MIN_LENGTH} and ${PASSWORD_MAX_LENGTH} characters, and not your email address.`}
            />
            <PasswordField
              label="Confirm new password"
              autoComplete="new-password"
              required
              fullWidth
              value={confirm}
              onChange={(event) => setConfirm(event.target.value)}
              error={!!errors.confirm}
              helperText={errors.confirm}
            />
            <Typography variant="body2" color="text.secondary">
              Changing your password signs you out on your other devices.
            </Typography>
            <Box>
              <Button type="submit" variant="contained" disabled={busy}>
                {busy ? 'Saving…' : 'Change password'}
              </Button>
            </Box>
          </Stack>
        </CardContent>
      </Card>

      <Divider />
      <Box>
        <Button variant="outlined" color="secondary" onClick={onSignOut}>
          Sign out
        </Button>
      </Box>
    </Stack>
  );
}
