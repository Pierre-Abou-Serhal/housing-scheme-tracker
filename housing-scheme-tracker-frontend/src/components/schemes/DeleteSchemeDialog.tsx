import { useState } from 'react';
import { useNavigate } from 'react-router';
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material';
import ConflictAlert from '../shared/ConflictAlert';
import { useNotify } from '../shared/Notifications';
import { useQueryClient } from '@tanstack/react-query';
import { schemeKeys, useDeleteScheme } from '../../hooks/useSchemes';
import { ApiError } from '../../services/apiClient';
import type { Scheme } from '../../services/schemeService';
import { messages, schemeDeletedMessage } from '../../utils/messages';

/**
 * Delete scheme (FSD D-02, §4.4). Admins only. The scheme name must be typed to enable the button.
 * On success, goes to the Pipeline with message M-11.
 */
export default function DeleteSchemeDialog({ scheme, open, onClose }: { scheme: Scheme; open: boolean; onClose: () => void }) {
  const navigate = useNavigate();
  const notify = useNotify();
  const deleteScheme = useDeleteScheme(scheme.id);
  const queryClient = useQueryClient();
  const [typed, setTyped] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [conflict, setConflict] = useState<string | null | undefined>(undefined);

  const matches = typed.trim() === scheme.name;

  function close() {
    setTyped('');
    setError(null);
    setConflict(undefined);
    onClose();
  }

  async function confirm() {
    setError(null);
    setConflict(undefined);
    try {
      await deleteScheme.mutateAsync(scheme.version);
      notify(schemeDeletedMessage(scheme.name));
      navigate('/schemes', { replace: true });
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === 'VERSION_CONFLICT') {
        setConflict(caught.traceId);
      } else if (caught instanceof ApiError && caught.status !== 0 && caught.code !== 'INTERNAL_ERROR') {
        setError(caught.message);
      } else {
        setError(`${messages.M19_unexpected}${caught instanceof ApiError && caught.traceId ? ` ${caught.traceId}` : ''}.`);
      }
    }
  }

  return (
    <Dialog open={open} onClose={close} fullWidth maxWidth="sm" aria-labelledby="delete-scheme-title">
      <DialogTitle id="delete-scheme-title">Delete {scheme.name}?</DialogTitle>
      <DialogContent>
        <Stack spacing={2.5}>
          {conflict !== undefined && (
            <ConflictAlert
              traceId={conflict}
              onReload={() => {
                close();
                void queryClient.invalidateQueries({ queryKey: schemeKeys.detail(scheme.id) });
              }}
            />
          )}
          {error && <Alert severity="error">{error}</Alert>}
          <Typography variant="body1">
            This permanently removes the scheme. Its history will still be available to Admins under Audit. This cannot
            be undone.
          </Typography>
          <TextField
            label="Type the scheme name to confirm"
            value={typed}
            onChange={(event) => setTyped(event.target.value)}
            autoComplete="off"
            fullWidth
          />
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button variant="outlined" color="secondary" onClick={close}>
          Cancel
        </Button>
        <Button variant="contained" color="error" onClick={confirm} disabled={!matches || deleteScheme.isPending}>
          {deleteScheme.isPending ? 'Deleting…' : 'Delete scheme'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
