import { Box, CircularProgress } from '@mui/material'

export function PageLoader({ fullScreen = false }: { fullScreen?: boolean }) {
  return (
    <Box
      role="status"
      aria-label="Yükleniyor"
      sx={{ display: 'flex', alignItems: 'center', justifyContent: 'center', minHeight: fullScreen ? '100vh' : 240 }}
    >
      <CircularProgress />
    </Box>
  )
}
