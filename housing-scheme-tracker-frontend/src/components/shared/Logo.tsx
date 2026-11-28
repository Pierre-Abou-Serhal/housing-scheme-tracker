import { useId } from 'react';
import { Box, type SxProps, type Theme } from '@mui/material';

/**
 * The Housing Scheme Tracker logo: the letters HST drawn as rounded strokes (so it never depends on a
 * font), coloured with the brand gradient from the UI Style Guide §2.4, green at the bottom left to blue
 * at the top right. The same drawing is used for the favicon (public/favicon.svg).
 */
export default function Logo({ height = 28, title = 'HST', sx }: { height?: number; title?: string | null; sx?: SxProps<Theme> }) {
  const gradientId = `hst-logo-${useId().replace(/:/g, '')}`;

  return (
    <Box
      component="svg"
      viewBox="0 0 120 48"
      role={title ? 'img' : undefined}
      aria-label={title ?? undefined}
      aria-hidden={title ? undefined : true}
      focusable="false"
      sx={{ height, width: height * 2.5, flexShrink: 0, display: 'block', ...sx }}
    >
      <defs>
        <linearGradient id={gradientId} gradientUnits="userSpaceOnUse" x1="0" y1="48" x2="120" y2="0">
          <stop offset="0" stopColor="#08EC40" />
          <stop offset="0.45" stopColor="#189C93" />
          <stop offset="0.8" stopColor="#1E42DA" />
          <stop offset="1" stopColor="#579CFE" />
        </linearGradient>
      </defs>
      <g fill="none" stroke={`url(#${gradientId})`} strokeWidth="9" strokeLinecap="round" strokeLinejoin="round">
        <path d="M8 8V40M8 24H32M32 8V40" />
        <path d="M68 13C64 8 46 7 46 16.5C46 26 68 22 68 31.5C68 41 49 41 45 35" />
        <path d="M82 8H112M97 8V40" />
      </g>
    </Box>
  );
}
