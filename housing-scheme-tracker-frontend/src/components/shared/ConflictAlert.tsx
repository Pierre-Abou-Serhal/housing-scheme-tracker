import { Alert, Box, Button, Typography } from '@mui/material';
import { messages } from '../../utils/messages';

/**
 * Message M-12 (FSD §4.5): someone else saved first. Shows the trace reference, and a Reload button that
 * discards the unsaved changes and shows the latest version.
 */
export default function ConflictAlert({ traceId, onReload }: { traceId: string | null; onReload: () => void }) {
  return (
    <Alert
      severity="warning"
      role="alert"
      action={
        <Button color="inherit" size="small" onClick={onReload}>
          Reload
        </Button>
      }
    >
      <Box>
        {messages.M12_versionConflict}
        {traceId && (
          <Typography variant="caption" component="p" sx={{ mt: 0.5 }}>
            Reference: {traceId}
          </Typography>
        )}
      </Box>
    </Alert>
  );
}
