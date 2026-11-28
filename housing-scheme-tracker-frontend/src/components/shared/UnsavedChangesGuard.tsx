import { useEffect } from 'react';
import { useBlocker } from 'react-router';
import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle } from '@mui/material';

/**
 * Asks before leaving a page with unsaved changes (BRD FR-2.6, FSD §5.6): a dialog for links inside the
 * app, and the browser's own prompt for closing or reloading the tab.
 */
export default function UnsavedChangesGuard({ when }: { when: boolean }) {
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) => when && currentLocation.pathname !== nextLocation.pathname,
  );

  useEffect(() => {
    if (!when) {
      return undefined;
    }
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [when]);

  return (
    <Dialog open={blocker.state === 'blocked'} onClose={() => blocker.reset?.()} aria-labelledby="unsaved-title">
      <DialogTitle id="unsaved-title">Leave this page?</DialogTitle>
      <DialogContent>
        <DialogContentText>You have changes that have not been saved. If you leave now, they will be lost.</DialogContentText>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button variant="outlined" color="secondary" onClick={() => blocker.proceed?.()}>
          Leave without saving
        </Button>
        <Button variant="contained" onClick={() => blocker.reset?.()} autoFocus>
          Stay on this page
        </Button>
      </DialogActions>
    </Dialog>
  );
}
