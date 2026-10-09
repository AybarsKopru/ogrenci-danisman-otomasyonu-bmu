import { trTR } from '@mui/material/locale'
import { alpha, createTheme } from '@mui/material/styles'

/**
 * Tasarım dili: sade, kurumsal, okunaklı. Renk çiftlerinin hepsi WCAG AA kontrast eşiğini (4.5:1) geçer.
 * Metin hiyerarşisi: başlıklar en koyu ton (slate-900), gövde metni orta ton (slate-600),
 * alan etiketleri küçük, büyük harfli ve soluk (slate-500); böylece başlık ile altındaki metin birbirinden ayrışır.
 */
export const slate = {
  50: '#f8fafc',
  100: '#f1f5f9',
  200: '#e2e8f0',
  300: '#cbd5e1',
  400: '#94a3b8',
  500: '#64748b',
  600: '#475569',
  700: '#334155',
  800: '#1e293b',
  900: '#0f172a',
} as const

/** Yumuşak (açık zeminli) durum etiketleri için zemin/yazı çiftleri. */
export const tones = {
  neutral: { bg: slate[100], fg: slate[700] },
  primary: { bg: '#dbeafe', fg: '#1e40af' },
  success: { bg: '#dcfce7', fg: '#166534' },
  warning: { bg: '#fef3c7', fg: '#92400e' },
  error: { bg: '#fee2e2', fg: '#991b1b' },
  info: { bg: '#e0f2fe', fg: '#075985' },
  secondary: { bg: '#ccfbf1', fg: '#115e59' },
} as const
export type Tone = keyof typeof tones

/** Kenar menü (koyu) renkleri */
export const sidebar = {
  bg: slate[900],
  text: slate[300],
  muted: slate[400],
  hover: 'rgba(255, 255, 255, 0.06)',
  selectedBg: '#1e3a8a',
  selectedText: '#ffffff',
  accent: '#60a5fa',
} as const

const shadow = {
  card: `0 1px 2px ${alpha(slate[900], 0.04)}, 0 1px 3px ${alpha(slate[900], 0.06)}`,
  raised: `0 10px 30px ${alpha(slate[900], 0.12)}`,
}

export const theme = createTheme(
  {
    palette: {
      primary: { main: '#2563eb', dark: '#1d4ed8', light: '#60a5fa', contrastText: '#ffffff' },
      secondary: { main: '#0f766e', contrastText: '#ffffff' },
      success: { main: '#15803d' },
      warning: { main: '#b45309' },
      error: { main: '#dc2626' },
      info: { main: '#0369a1' },
      text: { primary: slate[900], secondary: slate[600] },
      background: { default: slate[100], paper: '#ffffff' },
      divider: slate[200],
      action: { hover: alpha(slate[900], 0.04), selected: alpha('#2563eb', 0.08) },
    },
    shape: { borderRadius: 10 },
    typography: {
      fontFamily: '"Inter Variable", Inter, system-ui, "Segoe UI", Arial, sans-serif',
      h4: { fontWeight: 700, letterSpacing: '-0.02em' },
      h5: { fontWeight: 700, letterSpacing: '-0.015em', color: slate[900] },
      h6: { fontWeight: 650, letterSpacing: '-0.01em' },
      subtitle1: { fontWeight: 600 },
      subtitle2: { fontWeight: 600 },
      body2: { lineHeight: 1.55 },
      button: { textTransform: 'none', fontWeight: 600 },
      overline: { fontSize: '0.6875rem', fontWeight: 600, letterSpacing: '0.06em', lineHeight: 1.6, color: slate[500] },
    },
    components: {
      MuiCssBaseline: {
        styleOverrides: {
          body: { WebkitFontSmoothing: 'antialiased', MozOsxFontSmoothing: 'grayscale' },
          '::selection': { backgroundColor: '#bfdbfe' },
        },
      },
      MuiButton: {
        defaultProps: { disableElevation: true },
        styleOverrides: {
          root: { borderRadius: 8, paddingInline: 14 },
          outlined: { borderColor: slate[300], '&:hover': { borderColor: slate[400], backgroundColor: slate[50] } },
        },
      },
      MuiIconButton: { styleOverrides: { root: { borderRadius: 8 } } },
      MuiTextField: { defaultProps: { size: 'small', fullWidth: true } },
      MuiFormControl: { defaultProps: { size: 'small' } },
      MuiOutlinedInput: {
        styleOverrides: {
          root: {
            borderRadius: 8,
            backgroundColor: '#ffffff',
            '& .MuiOutlinedInput-notchedOutline': { borderColor: slate[300] },
            '&:hover .MuiOutlinedInput-notchedOutline': { borderColor: slate[400] },
          },
        },
      },
      MuiInputLabel: { styleOverrides: { root: { color: slate[600] } } },
      // Kapalı alanın açıklaması (ör. "Önce fakülte seçin.") da okunabilir kalmalı (WCAG AA kontrast)
      MuiFormHelperText: { styleOverrides: { root: { marginLeft: 2, color: slate[500], '&.Mui-disabled': { color: slate[600] } } } },
      MuiCard: {
        defaultProps: { variant: 'outlined' },
        styleOverrides: { root: { borderRadius: 12, borderColor: slate[200], boxShadow: shadow.card } },
      },
      MuiPaper: {
        styleOverrides: {
          outlined: { borderColor: slate[200] },
          elevation8: { boxShadow: shadow.raised },
        },
      },
      MuiDialog: { styleOverrides: { paper: { borderRadius: 14, boxShadow: shadow.raised } } },
      MuiDialogTitle: { styleOverrides: { root: { fontWeight: 700, fontSize: '1.125rem' } } },
      MuiChip: {
        defaultProps: { size: 'small' },
        styleOverrides: { root: { fontWeight: 600, borderRadius: 6 } },
      },
      MuiTableCell: {
        styleOverrides: {
          root: { borderColor: slate[100] },
          head: {
            fontWeight: 600,
            fontSize: '0.75rem',
            letterSpacing: '0.04em',
            textTransform: 'uppercase',
            color: slate[600],
            backgroundColor: slate[50],
            borderColor: slate[200],
            whiteSpace: 'nowrap',
          },
        },
      },
      MuiTableRow: { styleOverrides: { root: { '&.MuiTableRow-hover:hover': { backgroundColor: slate[50] } } } },
      MuiTabs: { styleOverrides: { indicator: { height: 3, borderRadius: '3px 3px 0 0' } } },
      MuiTab: { styleOverrides: { root: { textTransform: 'none', fontWeight: 600, minHeight: 48 } } },
      MuiAlert: {
        styleOverrides: {
          // Açık zeminli uyarılara kendi renginde ince kenarlık: arka planla karışmasın
          root: ({ theme: t, ownerState }) => ({
            borderRadius: 10,
            alignItems: 'flex-start',
            ...(ownerState.variant !== 'filled' && ownerState.variant !== 'outlined' && ownerState.severity
              ? { border: `1px solid ${alpha(t.palette[ownerState.severity].main, 0.2)}` }
              : {}),
          }),
        },
      },
      MuiTooltip: {
        defaultProps: { arrow: true },
        styleOverrides: { tooltip: { backgroundColor: slate[800], fontSize: '0.75rem' }, arrow: { color: slate[800] } },
      },
      MuiLinearProgress: { styleOverrides: { root: { borderRadius: 4 } } },
      MuiMenu: { styleOverrides: { paper: { borderRadius: 10, border: `1px solid ${slate[200]}` } } },
    },
  },
  trTR,
)
