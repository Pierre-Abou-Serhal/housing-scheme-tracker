import { useState } from 'react';
import { Alert, Box, Button, Stack, Typography } from '@mui/material';
import ContentCopyOutlined from '@mui/icons-material/ContentCopyOutlined';
import type { TemporaryPassword } from '../../services/userService';
import { formatDateTime } from '../../utils/formatDate';

/**
 * The temporary-password panel (FSD §5.9): the password in large, clear text with a Copy button. It is
 * shown only once; if it is lost, the Admin must reset it again.
 */
export default function TemporaryPasswordPanel({ issued }: { issued: TemporaryPassword }) {
  const [copied, setCopied] = useState(false);

  async function copy() {
    try {
      await navigator.clipboard.writeText(issued.temporaryPassword);
      setCopied(true);
    } catch {
      setCopied(false);
    }
  }

  return (
    <Stack spacing={2}>
      <Box
        sx={{
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 2,
          p: 2,
          border: 1,
          borderColor: 'divider',
          borderRadius: 1,
          bgcolor: 'primary.light',
        }}
      >
        <Typography
          component="p"
          aria-label="Temporary password"
          sx={{ fontFamily: 'ui-monospace, SFMono-Regular, Consolas, monospace', fontSize: 22, letterSpacing: 1, overflowWrap: 'anywhere' }}
        >
          {issued.temporaryPassword}
        </Typography>
        <Button variant="outlined" color="secondary" startIcon={<ContentCopyOutlined />} onClick={copy} sx={{ flexShrink: 0 }}>
          {copied ? 'Copied' : 'Copy'}
        </Button>
      </Box>
      <Alert severity="warning">
        Give this password to {issued.user.name} securely. It is shown only once and expires on{' '}
        {formatDateTime(issued.temporaryPasswordExpiresAt)}. They will be asked to choose a new password when they sign in.
      </Alert>
    </Stack>
  );
}
