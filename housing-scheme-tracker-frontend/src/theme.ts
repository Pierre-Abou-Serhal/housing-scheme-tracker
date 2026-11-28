import { createTheme } from '@mui/material/styles';
import '@fontsource/inter/400.css';
import '@fontsource/inter/500.css';
import '@fontsource/inter/600.css';

// Built from the UI Style Guide §7. Components take colours from here, never hard-coded hex values.

export const tenureColours = {
  socialRent: '#142435',
  affordableRent: '#1E42DA',
  sharedOwnership: '#3E87F5',
  marketSale: '#0B9444',
} as const;

/** Status badge colours (UI Style Guide §2.6). Every pair is at least 4.5:1. */
export const statusColours = {
  APPRAISAL: { text: '#142435', background: '#E9ECF1', border: undefined },
  PLANNING: { text: '#1733B0', background: '#EEF2FD', border: undefined },
  ON_SITE: { text: '#FFFFFF', background: '#1E42DA', border: undefined },
  ON_HOLD: { text: '#9A5000', background: '#FFF4E0', border: undefined },
  COMPLETE: { text: '#08752D', background: '#E7F6EC', border: undefined },
  DROPPED: { text: '#5B6776', background: '#F5F7FA', border: '#D5DBE3' },
} as const;

/** Neutral surface for table headers, row hover and the totals panel (UI Style Guide §2.2). */
export const surface = '#F5F7FA';

export const brandGradient =
  'linear-gradient(45deg, #08EC40 0%, #189C93 45%, #1E42DA 80%, #579CFE 100%)';

export const theme = createTheme({
  palette: {
    primary: { main: '#1E42DA', dark: '#1733B0', light: '#EEF2FD', contrastText: '#FFFFFF' },
    secondary: { main: '#142435', contrastText: '#FFFFFF' },
    success: { main: '#08752D', light: '#E7F6EC' },
    error: { main: '#C62828', light: '#FDECEC' },
    warning: { main: '#9A5000', light: '#FFF4E0' },
    info: { main: '#1E42DA', light: '#EEF2FD' },
    text: { primary: '#142435', secondary: '#5B6776', disabled: '#9AA4B1' },
    divider: '#D5DBE3',
    background: { default: '#FFFFFF', paper: '#FFFFFF' },
  },
  shape: { borderRadius: 8 },
  spacing: 8,
  typography: {
    fontFamily: 'Inter, system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
    h1: { fontSize: 28, lineHeight: '36px', fontWeight: 600 },
    h2: { fontSize: 22, lineHeight: '30px', fontWeight: 600 },
    h3: { fontSize: 18, lineHeight: '26px', fontWeight: 600 },
    body1: { fontSize: 16, lineHeight: '24px' },
    body2: { fontSize: 14, lineHeight: '20px' },
    caption: { fontSize: 12, lineHeight: '16px', fontWeight: 500 },
    button: { textTransform: 'none', fontWeight: 500 },
  },
  components: {
    MuiButton: { defaultProps: { disableElevation: true } },
    MuiCard: { defaultProps: { variant: 'outlined' } },
    MuiPaper: { defaultProps: { elevation: 0 } },
  },
});
