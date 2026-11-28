import { useEffect, type ReactNode } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { Box, CircularProgress } from '@mui/material';
import { useSession, useSetSession } from '../../hooks/useSession';
import { PASSWORD_CHANGE_REQUIRED_EVENT, SESSION_ENDED_EVENT } from '../../services/apiClient';

/**
 * Shows its children only to signed-in users (FSD §5.1, §5.2).
 * - Signed out: go to /sign-in, remembering the page asked for.
 * - Temporary password: go to /change-password, unless `allowPasswordChange` (that page itself).
 * - A call that finds the session ended sends the user to sign in with message M-04.
 */
export default function RequireSession({
  children,
  allowPasswordChange = false,
}: {
  children: ReactNode;
  allowPasswordChange?: boolean;
}) {
  const session = useSession();
  const setSession = useSetSession();
  const location = useLocation();
  const navigate = useNavigate();
  const here = `${location.pathname}${location.search}`;

  useEffect(() => {
    const onEnded = () => {
      setSession(null);
      navigate(`/sign-in?reason=expired&returnUrl=${encodeURIComponent(here)}`, { replace: true });
    };
    const onPasswordChange = () => navigate('/change-password', { replace: true });

    window.addEventListener(SESSION_ENDED_EVENT, onEnded);
    window.addEventListener(PASSWORD_CHANGE_REQUIRED_EVENT, onPasswordChange);
    return () => {
      window.removeEventListener(SESSION_ENDED_EVENT, onEnded);
      window.removeEventListener(PASSWORD_CHANGE_REQUIRED_EVENT, onPasswordChange);
    };
  }, [here, navigate, setSession]);

  if (session.isPending) {
    return (
      <Box sx={{ display: 'grid', placeItems: 'center', minHeight: '60vh' }}>
        <CircularProgress aria-label="Loading" />
      </Box>
    );
  }

  if (!session.data) {
    return <Navigate to={`/sign-in?returnUrl=${encodeURIComponent(here)}`} replace />;
  }

  if (session.data.user.mustChangePassword && !allowPasswordChange) {
    return <Navigate to="/change-password" replace />;
  }

  return <>{children}</>;
}
