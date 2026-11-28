# Housing Scheme Tracker — UI Style Guide

| Item | Detail |
|---|---|
| Document | UI Style Guide |
| Version | 1.1 |
| Date | 28 November 2026 |
| Status | **Final — approved** |
| Applies to | `housing-scheme-tracker-frontend` (TSD §2.3, §3.3), mainly `src/theme.ts` |

### Change log

| Version | Date | Change |
|---|---|---|
| 1.0 | 28 November 2026 | First draft for review. |
| 1.1 | 28 November 2026 | Approved. Document finalised. |

---

## 1. Purpose

This guide sets the **boundaries** for how Housing Scheme Tracker looks: colours, type, spacing and the main components. It is deliberately short. Anything not covered here follows MUI's defaults.

The look should feel **calm, clear and professional**: a white workspace, navy text, one strong blue for actions, and the green-to-blue gradient used sparingly as a signature.

The colours are taken from the company logo (`SDS-Logo-Gradient-Navy.svg`): a navy wordmark and a mark that blends from green, through teal, to blue.

---

## 2. Colours

### 2.1 Brand colours

| Token | Hex | Sample use | Rules |
|---|---|---|---|
| `navy` | `#142435` | Main text, headings, top-bar text, Social rent in charts | The logo's wordmark colour. Use for text instead of pure black. |
| `blue` | `#1E42DA` | Primary buttons, links, selected navigation, focus ring, Affordable rent in charts | **The one action colour.** 7.4:1 on white. |
| `blueDark` | `#1733B0` | Hover and pressed state of `blue` | |
| `blueTint` | `#EEF2FD` | Selected rows, selected navigation background, info messages | Background only. |
| `sky` | `#3E87F5` | Shared ownership in charts | 3.5:1 on white. Graphics only, never body text. |
| `green` | `#0B9444` | Market sale in charts | 3.9:1 on white. Graphics only. |
| `brandGreen` | `#08EC40` | Brand gradient only | Too light for text or chart fills (1.6:1 on white). |
| `brandTeal` | `#189C93` | Brand gradient only | |
| `brandSky` | `#579CFE` | Brand gradient only | |

### 2.2 Neutral colours

| Token | Hex | Use |
|---|---|---|
| `background` | `#FFFFFF` | **Main page background.** Cards, dialogs and the top bar are white too. |
| `surface` | `#F5F7FA` | Table headers, row hover, totals panel, read-only fields. |
| `border` | `#D5DBE3` | Card and table borders, dividers, input borders. |
| `gridline` | `#E6EAF0` | Chart gridlines. |
| `textSecondary` | `#5B6776` | Labels, help text, table column headers, timestamps. 5.8:1 on white. |
| `textDisabled` | `#9AA4B1` | Disabled controls only. |

### 2.3 Message colours

Each message colour has a strong colour for text and icons, and a pale tint for the background.

| Meaning | Text and icon | Background | Used for |
|---|---|---|---|
| Success | `#08752D` | `#E7F6EC` | Confirmation messages (M-07 to M-11, M-13, M-16, M-17, M-20). |
| Error | `#C62828` | `#FDECEC` | Errors, validation messages, Delete and Remove buttons. |
| Warning | `#9A5000` | `#FFF4E0` | Final-status warning in the status dialog, the temporary-password panel. |
| Info | `#1E42DA` | `#EEF2FD` | Neutral notices. |

### 2.4 Brand gradient

```css
--brand-gradient: linear-gradient(45deg, #08EC40 0%, #189C93 45%, #1E42DA 80%, #579CFE 100%);
```

The gradient follows the logo: green at the bottom left, blending to blue at the top right.

| Use it for | Never use it for |
|---|---|
| A 3 px strip along the bottom edge of the top bar. | Buttons, badges or links. |
| The left panel of the Sign-in page (S-01), next to the white sign-in form. | Behind any text. |
| The forced password-change page (S-02), the same way. | Charts or data. |

### 2.5 Tenure colours (charts and legends)

Each tenure has one fixed colour, used on every chart and legend (FSD §5.3).

| Tenure | Colour | Hex |
|---|---|---|
| Social rent | Navy | `#142435` |
| Affordable rent | Blue | `#1E42DA` |
| Shared ownership | Sky | `#3E87F5` |
| Market sale | Green | `#0B9444` |

These were chosen because they differ in **both** shade and lightness, so they can still be told apart with common colour-vision deficiencies. All four have at least 3:1 contrast against white. To help further:

- stacked bar segments are separated by a 2 px white gap;
- legends always show the tenure name, never colour alone;
- every chart has the "Show as table" option (FSD §5.3).

### 2.6 Status badges

Badges are pill-shaped, with a pale background and dark text (all at least 4.5:1).

| Status | Text | Background |
|---|---|---|
| Appraisal | `#142435` | `#E9ECF1` |
| Planning | `#1733B0` | `#EEF2FD` |
| On site | `#FFFFFF` | `#1E42DA` |
| On hold | `#9A5000` | `#FFF4E0` |
| Complete | `#08752D` | `#E7F6EC` |
| Dropped | `#5B6776` | `#F5F7FA`, with a `#D5DBE3` border |

The badge always shows the status label in words. Colour is never the only signal.

---

## 3. Typography

| Item | Rule |
|---|---|
| Font | **Inter**, bundled with the app through the `@fontsource/inter` npm package (not loaded from Google, so it works with the strict Content-Security-Policy in TSD §5.5). Fallback: `system-ui, -apple-system, "Segoe UI", Roboto, sans-serif`. |
| Weights | 400 (regular), 500 (medium, for labels and buttons), 600 (semi-bold, for headings and key figures). Nothing heavier. |
| Figures | Money, homes and percentages use **tabular numbers** (`font-variant-numeric: tabular-nums`) and are right-aligned in tables, so columns line up. |
| Case | Sentence case everywhere ("New scheme", not "New Scheme"). Buttons are not upper-case (MUI's default upper-case is turned off). |

| Style | Size / line height | Weight | Use |
|---|---|---|---|
| `h1` | 28 / 36 px | 600 | Page title (one per page) |
| `h2` | 22 / 30 px | 600 | Section titles, dialog titles |
| `h3` | 18 / 26 px | 600 | Card titles, tab content headings |
| `figure` | 28 / 36 px | 600 | Dashboard headline numbers |
| `body1` | 16 / 24 px | 400 | Default text, form fields |
| `body2` | 14 / 20 px | 400 | Tables, help text, history entries |
| `caption` | 12 / 16 px | 500 | Badges, chart labels, timestamps |

---

## 4. Layout and spacing

| Item | Rule |
|---|---|
| Spacing | 8 px grid. Use multiples of 4 px only (4, 8, 12, 16, 24, 32, 48). |
| Page width | Content up to **1280 px** wide, centred. Forms up to **720 px**. |
| Page padding | 32 px on desktop, 16 px below 768 px (TSD §2.3). |
| Corners | **8 px** radius on cards, inputs, buttons and dialogs, echoing the logo's rounded corners. Badges are fully rounded. |
| Depth | Flat. Separate areas with `border` lines, not shadows. Only dialogs and menus have a soft shadow. |
| Top bar | White, 64 px high. Product name "Housing Scheme Tracker" in `navy`, 600 weight, on the left, followed by the navigation. Organisation name and user menu on the right. The brand gradient strip runs along its bottom edge. |
| Navigation | Text links in `navy`. The current page uses `blue` text with a 2 px `blue` underline. Below 768 px it collapses into a menu button (FSD §2.3). |

---

## 5. Components

| Component | Rules |
|---|---|
| **Primary button** | Filled `blue`, white text, `blueDark` on hover. **At most one per screen or dialog**, for the main action (Save, Create scheme, Confirm). |
| **Secondary button** | White with a `border` outline and `navy` text. For Cancel, Export CSV, Reset filters. |
| **Danger button** | Filled error red `#C62828`, white text. Only for Delete scheme and Remove user, and only inside their confirmation dialogs. |
| **Text button / link** | `blue` text, underlined on hover. |
| **Inputs** | MUI outlined inputs, white background, `border` outline, `blue` outline when focused, error red when invalid. Labels sit above the field. Help and error text below. Money inputs show a "£" prefix and right-align their value. |
| **Tables** | White, `surface` header row with `textSecondary` 14 px medium labels, `border` lines between rows, `surface` on row hover. Number columns right-aligned. No zebra stripes. |
| **Cards and tiles** | White, 1 px `border`, 8 px radius, 24 px padding. Dashboard tiles: label in `textSecondary`, figure in `navy` `figure` style. |
| **Dialogs** | Up to 560 px wide. Title, content, then buttons on the right: secondary first, primary last. |
| **Messages (toasts)** | Top-right on desktop, top on phones. Tint background, coloured left border (4 px), icon and text in the strong colour (§2.3). |
| **Tabs** | `navy` text. The active tab uses `blue` text and a 2 px `blue` underline. |
| **Icons** | MUI Material Icons, **outlined** style, 20 or 24 px, in `navy` or `textSecondary`. Icons go with a text label, except universal ones (close, menu, copy) which have an accessible name. |
| **Empty states** | Centred, short `body1` text in `textSecondary`, with the relevant action button below (FSD §5.3, §5.4). No illustrations in this version. |
| **Loading** | Skeleton placeholders for tables, tiles and charts. A small spinner inside a button while it saves. |

---

## 6. Accessibility boundaries

These keep the look within WCAG 2.2 AA (BRD NFR-6):

- Body text is at least 4.5:1 against its background, and large text and graphics at least 3:1. Every pairing in this guide meets this.
- **Focus ring:** a 2 px `blue` outline with a 2 px white gap, on every interactive element. It is never removed.
- Colour is never the only way information is shown: statuses have words, chart segments have legends and tables, and errors have text as well as red.
- Touch targets are at least 44 × 44 px on phones.
- Text can be resized to 200% without content being cut off.

---

## 7. MUI theme starting point

`src/theme.ts` should start from this and change nothing outside these boundaries:

```ts
import { createTheme } from '@mui/material/styles';
import '@fontsource/inter/400.css';
import '@fontsource/inter/500.css';
import '@fontsource/inter/600.css';

export const tenureColours = {
  socialRent: '#142435',
  affordableRent: '#1E42DA',
  sharedOwnership: '#3E87F5',
  marketSale: '#0B9444',
} as const;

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
```

---

## 8. Out of scope for this version

- Dark mode.
- Showing the company logo inside the app (the logo is used here only as the colour reference).
- Illustrations, animations beyond MUI's defaults, and custom icon sets.
- Printing styles.
