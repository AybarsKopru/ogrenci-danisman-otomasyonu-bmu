import { createTheme } from '@mui/material/styles'
import { trTR } from '@mui/material/locale'

/** Kurumsal, sade tema. trTR: tablo sayfalama gibi hazır bileşen metinleri Türkçe. */
export const theme = createTheme(
  {
    palette: {
      primary: { main: '#1e40af' },
      secondary: { main: '#0f766e' },
      background: { default: '#f4f6fa', paper: '#ffffff' },
    },
    shape: { borderRadius: 8 },
    typography: {
      fontFamily: 'Roboto, system-ui, "Segoe UI", Arial, sans-serif',
      h4: { fontWeight: 600 },
      h5: { fontWeight: 600 },
      h6: { fontWeight: 600 },
      button: { textTransform: 'none', fontWeight: 600 },
    },
    components: {
      MuiButton: { defaultProps: { disableElevation: true } },
      MuiTextField: { defaultProps: { size: 'small', fullWidth: true } },
      MuiFormControl: { defaultProps: { size: 'small' } },
      MuiCard: { defaultProps: { variant: 'outlined' } },
      MuiChip: { defaultProps: { size: 'small' } },
      MuiTableCell: {
        styleOverrides: {
          head: ({ theme }) => ({ fontWeight: 600, backgroundColor: theme.palette.grey[50], whiteSpace: 'nowrap' }),
        },
      },
      MuiTooltip: { defaultProps: { arrow: true } },
    },
  },
  trTR,
)
