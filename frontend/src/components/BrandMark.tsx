import SchoolIcon from '@mui/icons-material/School'
import { Box, Stack, Typography } from '@mui/material'

/** Uygulama logosu: degrade zeminli kare içinde kep simgesi + isteğe bağlı uygulama adı. */
export function BrandMark({ size = 36, showName = true, inverted = false }: { size?: number; showName?: boolean; inverted?: boolean }) {
  return (
    <Stack direction="row" spacing={1.25} sx={{ alignItems: 'center', minWidth: 0 }}>
      <Box
        aria-hidden
        sx={{
          width: size,
          height: size,
          flexShrink: 0,
          borderRadius: 2,
          display: 'grid',
          placeItems: 'center',
          color: '#ffffff',
          background: 'linear-gradient(135deg, #3b82f6 0%, #1d4ed8 55%, #1e3a8a 100%)',
          boxShadow: inverted ? 'none' : '0 4px 12px rgba(37, 99, 235, 0.35)',
          '& svg': { fontSize: size * 0.58 },
        }}
      >
        <SchoolIcon />
      </Box>
      {showName && (
        <Box sx={{ minWidth: 0 }}>
          <Typography sx={{ fontWeight: 700, lineHeight: 1.15, fontSize: '0.95rem', color: inverted ? '#ffffff' : 'text.primary' }} noWrap>
            Öğrenci Danışman
          </Typography>
          <Typography sx={{ fontSize: '0.75rem', lineHeight: 1.2, color: inverted ? '#cbd5e1' : 'text.secondary' }} noWrap>
            Otomasyon Sistemi
          </Typography>
        </Box>
      )}
    </Stack>
  )
}
