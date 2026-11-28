import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import { Alert, Snackbar } from '@mui/material';

type Severity = 'success' | 'error' | 'info' | 'warning';

interface Notification {
  id: number;
  message: string;
  severity: Severity;
}

const NotifyContext = createContext<(message: string, severity?: Severity) => void>(() => {});

/**
 * Success and error messages (FSD §2.3, UI Style Guide §5): top-right on desktop, top on phones.
 * Success messages disappear after 5 seconds; errors stay until closed.
 */
export function NotificationProvider({ children }: { children: ReactNode }) {
  const [current, setCurrent] = useState<Notification | null>(null);

  const notify = useCallback((message: string, severity: Severity = 'success') => {
    setCurrent({ id: Date.now(), message, severity });
  }, []);

  const close = () => setCurrent(null);
  const value = useMemo(() => notify, [notify]);

  return (
    <NotifyContext.Provider value={value}>
      {children}
      <Snackbar
        key={current?.id}
        open={current !== null}
        onClose={(_, reason) => reason !== 'clickaway' && close()}
        autoHideDuration={current?.severity === 'error' ? null : 5000}
        anchorOrigin={{ vertical: 'top', horizontal: 'right' }}
      >
        {current ? (
          <Alert severity={current.severity} variant="standard" onClose={close} sx={{ borderLeft: 4, borderColor: `${current.severity}.main` }}>
            {current.message}
          </Alert>
        ) : undefined}
      </Snackbar>
    </NotifyContext.Provider>
  );
}

// eslint-disable-next-line react-refresh/only-export-components
export function useNotify() {
  return useContext(NotifyContext);
}
