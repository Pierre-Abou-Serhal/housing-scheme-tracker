import { useState, type ReactNode } from 'react';
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack, Typography } from '@mui/material';
import TemporaryPasswordPanel from '../shared/TemporaryPasswordPanel';
import { useNotify } from '../shared/Notifications';
import type { TemporaryPassword } from '../../services/userService';
import { errorMessage } from '../../utils/messages';

interface ConfirmUserActionDialogProps {
  open: boolean;
  onClose: () => void;
  title: string;
  /** What will happen, in plain words (FSD §5.9). */
  description: ReactNode;
  confirmLabel: string;
  danger?: boolean;
  /** Runs the action. Returns a temporary password to show, or nothing. */
  action: () => Promise<TemporaryPassword | void>;
  /** The success message (FSD §8). */
  successMessage: string;
}

/**
 * Confirm, act, then either close with a message or show the temporary password once (FSD D-05, D-06,
 * D-07). Errors such as M-15 (last Admin) are shown in the dialog.
 */
export default function ConfirmUserActionDialog({
  open,
  onClose,
  title,
  description,
  confirmLabel,
  danger = false,
  action,
  successMessage,
}: ConfirmUserActionDialogProps) {
  const notify = useNotify();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [issued, setIssued] = useState<TemporaryPassword | null>(null);

  function close() {
    setError(null);
    setIssued(null);
    onClose();
  }

  async function confirm() {
    setBusy(true);
    setError(null);
    try {
      const result = await action();
      notify(successMessage);
      if (result) {
        setIssued(result);
      } else {
        close();
      }
    } catch (caught) {
      setError(errorMessage(caught));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open={open} onClose={issued ? undefined : close} fullWidth maxWidth="sm" aria-labelledby="user-action-title">
      <DialogTitle id="user-action-title">{issued ? 'Temporary password' : title}</DialogTitle>
      <DialogContent>
        {issued ? (
          <TemporaryPasswordPanel issued={issued} />
        ) : (
          <Stack spacing={2}>
            {error && <Alert severity="error">{error}</Alert>}
            <Typography variant="body1">{description}</Typography>
          </Stack>
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        {issued ? (
          <Button variant="contained" onClick={close}>
            Done
          </Button>
        ) : (
          <>
            <Button variant="outlined" color="secondary" onClick={close}>
              Cancel
            </Button>
            <Button variant="contained" color={danger ? 'error' : 'primary'} onClick={confirm} disabled={busy}>
              {busy ? 'Working…' : confirmLabel}
            </Button>
          </>
        )}
      </DialogActions>
    </Dialog>
  );
}
