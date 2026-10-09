import LockOutlinedIcon from '@mui/icons-material/LockOutlined'
import SearchOffIcon from '@mui/icons-material/SearchOff'
import { Box, Button, Typography } from '@mui/material'
import type { ReactNode } from 'react'
import { Link as RouterLink } from 'react-router'
import { usePageTitle } from '../lib/hooks'

interface StateProps {
  icon?: ReactNode
  title: string
  description?: ReactNode
  action?: ReactNode
}

/** Boş liste, yetki yok, bulunamadı gibi durumlar için ortalanmış bilgi kutusu. */
export function EmptyState({ icon, title, description, action }: StateProps) {
  return (
    <Box sx={{ textAlign: 'center', py: 6, px: 2, color: 'text.secondary' }}>
      {icon && (
        <Box
          aria-hidden
          sx={{
            width: 64,
            height: 64,
            mx: 'auto',
            mb: 2,
            borderRadius: '50%',
            display: 'grid',
            placeItems: 'center',
            bgcolor: '#dbeafe',
            color: '#1d4ed8',
            '& svg': { fontSize: 30 },
          }}
        >
          {icon}
        </Box>
      )}
      <Typography variant="h6" color="text.primary">
        {title}
      </Typography>
      {description && (
        <Typography variant="body2" sx={{ mt: 1, maxWidth: 520, mx: 'auto' }}>
          {description}
        </Typography>
      )}
      {action && <Box sx={{ mt: 2 }}>{action}</Box>}
    </Box>
  )
}

export function ForbiddenPage({ description }: { description?: string }) {
  usePageTitle('Yetkiniz yok')
  return (
    <EmptyState
      icon={<LockOutlinedIcon />}
      title="Bu sayfayı görüntüleme yetkiniz yok"
      description={description ?? 'Bu işlem rolünüz için açık değil. Bir yanlışlık olduğunu düşünüyorsanız sistem yöneticisiyle görüşün.'}
      action={
        <Button component={RouterLink} to="/" variant="outlined">
          Ana sayfaya dön
        </Button>
      }
    />
  )
}

export function NotFoundPage() {
  usePageTitle('Sayfa bulunamadı')
  return (
    <EmptyState
      icon={<SearchOffIcon />}
      title="Sayfa bulunamadı"
      description="Aradığınız sayfa taşınmış veya hiç var olmamış olabilir."
      action={
        <Button component={RouterLink} to="/" variant="outlined">
          Ana sayfaya dön
        </Button>
      }
    />
  )
}
