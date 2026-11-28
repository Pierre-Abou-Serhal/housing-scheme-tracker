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
  FormHelperText,
  FormLabel,
  Radio,
  RadioGroup,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import ConflictAlert from '../shared/ConflictAlert';
import { useNotify } from '../shared/Notifications';
import { useQueryClient } from '@tanstack/react-query';
import { schemeKeys, useChangeStatus } from '../../hooks/useSchemes';
import { ApiError } from '../../services/apiClient';
import type { Scheme } from '../../services/schemeService';
import { messages, statusChangedMessage } from '../../utils/messages';
import { moveLabel, statusLabels, type SchemeStatus } from '../../utils/schemeStatus';

const COMMENT_MAX = 500;
/**
 * Change status (FSD D-01): only the moves the API allows are offered. Final statuses carry a warning,
 * and Complete is shown disabled, with the reason, while the scheme has no homes.
 */
export default function ChangeStatusDialog({ scheme, open, onClose }: { scheme: Scheme; open: boolean; onClose: () => void }) {
  const notify = useNotify();
  const changeStatus = useChangeStatus(scheme.id);
  const queryClient = useQueryClient();
  const [selected, setSelected] = useState<SchemeStatus | ''>('');
  const [comment, setComment] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [conflict, setConflict] = useState<string | null | undefined>(undefined);

  const noHomes = scheme.metrics.totalHomes === 0;
  const final = selected === 'COMPLETE' || selected === 'DROPPED';

  function close() {
    setSelected('');
    setComment('');
    setError(null);
    setConflict(undefined);
    onClose();
  }

  async function confirm() {
    if (!selected) {
      return;
    }
    setError(null);
    setConflict(undefined);
    try {
      await changeStatus.mutateAsync({ toStatus: selected, comment, version: scheme.version });
      notify(statusChangedMessage(statusLabels[selected]));
      close();
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === 'VERSION_CONFLICT') {
        setConflict(caught.traceId);
      } else if (caught instanceof ApiError && caught.status !== 0 && caught.code !== 'INTERNAL_ERROR') {
        setError(caught.fieldMessage('comment') ?? caught.message);
      } else {
        setError(`${messages.M19_unexpected}${caught instanceof ApiError && caught.traceId ? ` ${caught.traceId}` : ''}.`);
      }
    }
  }

  return (
    <Dialog open={open} onClose={close} fullWidth maxWidth="sm" aria-labelledby="change-status-title">
      <DialogTitle id="change-status-title">Change status</DialogTitle>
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
            Current status: <strong>{statusLabels[scheme.status]}</strong>
          </Typography>

          <FormControl>
            <FormLabel id="new-status-label">New status</FormLabel>
            <RadioGroup
              aria-labelledby="new-status-label"
              value={selected}
              onChange={(event) => setSelected(event.target.value as SchemeStatus)}
            >
              {scheme.allowedTransitions.map((to) => {
                const disabled = to === 'COMPLETE' && noHomes;
                return (
                  <Stack key={to}>
                    <FormControlLabel
                      value={to}
                      control={<Radio />}
                      label={moveLabel(scheme.status, to, scheme.onHoldFromStatus)}
                      disabled={disabled}
                    />
                    {disabled && (
                      <FormHelperText sx={{ mt: -0.5, ml: 4 }}>
                        Add at least one home before marking the scheme complete.
                      </FormHelperText>
                    )}
                  </Stack>
                );
              })}
            </RadioGroup>
          </FormControl>

          <TextField
            label="Comment (optional)"
            placeholder="For example: planning refused"
            multiline
            minRows={2}
            value={comment}
            onChange={(event) => setComment(event.target.value.slice(0, COMMENT_MAX))}
            helperText={`${comment.length} of ${COMMENT_MAX} characters`}
          />

          {final && <Alert severity="warning">This is final. The scheme's status cannot be changed again.</Alert>}
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button variant="outlined" color="secondary" onClick={close}>
          Cancel
        </Button>
        <Button variant="contained" onClick={confirm} disabled={!selected || changeStatus.isPending}>
          {changeStatus.isPending ? 'Saving…' : 'Confirm'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
