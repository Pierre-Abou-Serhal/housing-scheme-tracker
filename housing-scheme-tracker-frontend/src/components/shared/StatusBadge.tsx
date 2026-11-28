import { Box } from '@mui/material';
import { statusColours } from '../../theme';
import { statusLabels, type SchemeStatus } from '../../utils/schemeStatus';

/**
 * A status badge (UI Style Guide §2.6): pill-shaped, pale background, dark text, and always the status
 * in words. On hold also shows the status it came from (FSD §5.4).
 */
export default function StatusBadge({ status, onHoldFrom }: { status: SchemeStatus; onHoldFrom?: SchemeStatus | null }) {
  const colours = statusColours[status];
  const label = status === 'ON_HOLD' && onHoldFrom ? `On hold (from ${statusLabels[onHoldFrom]})` : statusLabels[status];

  return (
    <Box
      component="span"
      sx={{
        display: 'inline-block',
        px: 1.25,
        py: 0.25,
        borderRadius: 999,
        typography: 'caption',
        whiteSpace: 'nowrap',
        color: colours.text,
        bgcolor: colours.background,
        border: colours.border ? `1px solid ${colours.border}` : 'none',
      }}
    >
      {label}
    </Box>
  );
}
