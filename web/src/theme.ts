import { createTheme, type ThemeOptions } from '@mui/material/styles'

export const tokens = {
  primary: '#2563EB',
  accent: '#087E8B',
  success: '#10B981',
  warning: '#F59E0B',
  danger: '#EF4444',
  violet: '#5366A6',
  bg0: '#F8FAFC',
  bg1: '#FFFFFF',
  bg2: '#F8FAFC',
  surface: '#FFFFFF',
  surfaceSolid: '#FFFFFF',
  surfaceAlt: '#F7F9FC',
  surfaceMuted: '#F2F5F9',
  border: '#E2E8F0',
  borderStrong: '#C8D2E0',
  textPrimary: '#172B4D',
  textSecondary: '#52637A',
  textMuted: '#7B8AA0',
  shadowSm: '0 1px 3px rgba(23, 43, 77, 0.06)',
  shadowMd: '0 6px 18px rgba(23, 43, 77, 0.08)',
  shadowLg: '0 16px 36px rgba(23, 43, 77, 0.12)',
}

export const chartColors = [
  tokens.primary,
  '#087E8B',
  tokens.success,
  tokens.warning,
  tokens.danger,
  tokens.violet,
  '#D16A45',
  '#73839A',
]

const options: ThemeOptions = {
  palette: {
    mode: 'light',
    primary: { main: tokens.primary, light: '#3B82F6', dark: '#1D4ED8' },
    secondary: { main: tokens.accent },
    success: { main: tokens.success },
    warning: { main: tokens.warning },
    error: { main: tokens.danger },
    info: { main: '#3981C5' },
    background: { default: tokens.bg2, paper: '#FFFFFF' },
    text: { primary: tokens.textPrimary, secondary: tokens.textSecondary, disabled: tokens.textMuted },
    divider: tokens.border,
  },
  shape: { borderRadius: 8 },
  typography: {
    fontFamily: "'Segoe UI Variable', 'Segoe UI', sans-serif",
    h1: { fontWeight: 700, letterSpacing: 0, color: tokens.textPrimary },
    h2: { fontWeight: 700, letterSpacing: 0, color: tokens.textPrimary },
    h3: { fontWeight: 700, letterSpacing: 0, color: tokens.textPrimary },
    h4: { fontWeight: 700, letterSpacing: 0, color: tokens.textPrimary },
    h5: { fontWeight: 700, color: tokens.textPrimary },
    h6: { fontWeight: 700, color: tokens.textPrimary },
    subtitle1: { fontWeight: 600 },
    subtitle2: { fontWeight: 600 },
    button: { textTransform: 'none', fontWeight: 600, letterSpacing: 0 },
    overline: { letterSpacing: 0, fontWeight: 700, fontSize: '0.68rem' },
  },
  components: {
    MuiCssBaseline: {
      styleOverrides: {
        body: {
          backgroundColor: tokens.bg2,
          color: tokens.textPrimary,
        },
      },
    },
    MuiPaper: {
      styleOverrides: {
        root: { backgroundImage: 'none' },
        rounded: { borderRadius: 8 },
      },
    },
    MuiCard: {
      defaultProps: { elevation: 0 },
      styleOverrides: {
        root: {
          background: '#FFFFFF',
          border: `1px solid ${tokens.border}`,
          borderRadius: 8,
          boxShadow: tokens.shadowSm,
          backgroundImage: 'none',
        },
      },
    },
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: {
        root: { borderRadius: 7, paddingInline: 16, fontWeight: 600 },
      },
    },
    MuiChip: {
      styleOverrides: {
        root: { fontWeight: 600, borderRadius: 6 },
      },
    },
    MuiTooltip: {
      styleOverrides: {
        tooltip: {
          background: '#FFFFFF',
          color: tokens.textPrimary,
          fontSize: '0.75rem',
          borderRadius: 8,
          padding: '6px 10px',
          boxShadow: tokens.shadowMd,
          border: `1px solid ${tokens.border}`,
        },
        arrow: { color: '#FFFFFF' },
      },
    },
    MuiOutlinedInput: {
      styleOverrides: {
        root: { background: '#FFFFFF', borderRadius: 7 },
      },
    },
    MuiAppBar: {
      styleOverrides: {
        root: { boxShadow: tokens.shadowSm },
      },
    },
    MuiDrawer: {
      styleOverrides: {
        paper: {
          background: '#FFFFFF',
          borderRight: `1px solid ${tokens.border}`,
          backgroundImage: 'none',
        },
      },
    },
    MuiDivider: {
      styleOverrides: { root: { borderColor: tokens.border } },
    },
  },
}

export const theme = createTheme(options)
export default theme
