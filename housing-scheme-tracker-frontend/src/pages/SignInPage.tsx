import { useState, type FormEvent } from 'react';
import { Navigate, useNavigate, useSearchParams } from 'react-router';
import { Alert, Button, Stack, TextField, Typography } from '@mui/material';
import AuthLayout from '../components/layout/AuthLayout';
import PasswordField from '../components/shared/PasswordField';
import { useSession, useSetSession } from '../hooks/useSession';
import { ApiError } from '../services/apiClient';
import { signIn } from '../services/authService';
import { safeReturnUrl } from '../utils/authRules';
import { messages, signInMessage } from '../utils/messages';

/** Sign in (FSD S-01, §6.1). */
export default function SignInPage() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const session = useSession();
  const setSession = useSetSession();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [submitted, setSubmitted] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const returnUrl = safeReturnUrl(searchParams.get('returnUrl'));
  const sessionEnded = searchParams.get('reason') === 'expired';

  if (session.data) {
    return <Navigate to={session.data.user.mustChangePassword ? '/change-password' : returnUrl} replace />;
  }

  const emailMissing = submitted && email.trim().length === 0;
  const passwordMissing = submitted && password.length === 0;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setSubmitted(true);
    setError(null);
    if (email.trim().length === 0 || password.length === 0) {
      return;
    }

    setBusy(true);
    try {
      const signedIn = await signIn(email.trim(), password);
      setSession(signedIn);
      navigate(signedIn.user.mustChangePassword ? '/change-password' : returnUrl, { replace: true });
    } catch (caught) {
      const code = caught instanceof ApiError ? caught.code : 'INTERNAL_ERROR';
      const reference = caught instanceof ApiError && caught.traceId ? ` ${caught.traceId}.` : '';
      setError(signInMessage(code) + (signInMessage(code) === messages.M19_unexpected ? reference : ''));
      // Clear the password for the next attempt without flagging the now-empty field as missing.
      setPassword('');
      setSubmitted(false);
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthLayout title="Sign in">
      <Stack component="form" spacing={2.5} noValidate onSubmit={onSubmit}>
        {sessionEnded && !error && <Alert severity="info">{messages.M04_sessionEnded}</Alert>}
        {error && (
          <Alert severity="error" role="alert">
            {error}
          </Alert>
        )}

        <TextField
          label="Email"
          type="email"
          autoComplete="username"
          autoFocus
          required
          fullWidth
          value={email}
          onChange={(event) => setEmail(event.target.value)}
          error={emailMissing}
          helperText={emailMissing ? 'Enter your email address.' : undefined}
        />
        <PasswordField
          label="Password"
          autoComplete="current-password"
          required
          fullWidth
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          error={passwordMissing}
          helperText={passwordMissing ? 'Enter your password.' : undefined}
        />

        <Button type="submit" variant="contained" size="large" disabled={busy}>
          {busy ? 'Signing in…' : 'Sign in'}
        </Button>

        <Typography variant="body2" color="text.secondary">
          Forgotten your password? Ask an Admin in your organisation to reset it.
        </Typography>
      </Stack>
    </AuthLayout>
  );
}
