import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router';
import { Alert, Button, Link, Stack, Typography } from '@mui/material';
import { useQueryClient } from '@tanstack/react-query';
import AuthLayout from '../components/layout/AuthLayout';
import PasswordField from '../components/shared/PasswordField';
import { useNotify } from '../components/shared/Notifications';
import { SESSION_QUERY_KEY, useSession, useSetSession } from '../hooks/useSession';
import { ApiError } from '../services/apiClient';
import { changePassword, signOut } from '../services/authService';
import { PASSWORD_MAX_LENGTH, PASSWORD_MIN_LENGTH, passwordProblem } from '../utils/authRules';
import { messages } from '../utils/messages';

/** Change password — forced (FSD S-02): shown after signing in with a temporary password. */
export default function ForcedPasswordChangePage() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const session = useSession();
  const setSession = useSetSession();
  const notify = useNotify();

  const [newPassword, setNewPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [submitted, setSubmitted] = useState(false);
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const email = session.data?.user.email ?? '';
  const newProblem = submitted ? passwordProblem(newPassword, email) : null;
  const confirmProblem = submitted && confirm !== newPassword ? messages.M06_passwordsDoNotMatch : null;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setSubmitted(true);
    setServerError(null);
    if (passwordProblem(newPassword, email) || confirm !== newPassword) {
      return;
    }

    setBusy(true);
    try {
      await changePassword(newPassword);
      await queryClient.invalidateQueries({ queryKey: SESSION_QUERY_KEY });
      notify(messages.M07_passwordChanged);
      navigate('/', { replace: true });
    } catch (caught) {
      setServerError(
        caught instanceof ApiError
          ? (caught.fieldMessage('newPassword') ?? caught.message)
          : `${messages.M19_unexpected}.`,
      );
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
    <AuthLayout title="Choose a new password">
      <Stack component="form" spacing={2.5} noValidate onSubmit={onSubmit}>
        <Typography variant="body1">
          You signed in with a temporary password. Choose a new password to continue.
        </Typography>
        {serverError && (
          <Alert severity="error" role="alert">
            {serverError}
          </Alert>
        )}

        <PasswordField
          label="New password"
          autoComplete="new-password"
          autoFocus
          required
          fullWidth
          value={newPassword}
          onChange={(event) => setNewPassword(event.target.value)}
          error={!!newProblem}
          helperText={newProblem ?? `Between ${PASSWORD_MIN_LENGTH} and ${PASSWORD_MAX_LENGTH} characters, and not your email address.`}
        />
        <PasswordField
          label="Confirm new password"
          autoComplete="new-password"
          required
          fullWidth
          value={confirm}
          onChange={(event) => setConfirm(event.target.value)}
          error={!!confirmProblem}
          helperText={confirmProblem ?? undefined}
        />

        <Button type="submit" variant="contained" size="large" disabled={busy}>
          {busy ? 'Saving…' : 'Save password'}
        </Button>
        <Link component="button" type="button" variant="body2" onClick={onSignOut} sx={{ alignSelf: 'flex-start' }}>
          Sign out
        </Link>
      </Stack>
    </AuthLayout>
  );
}
