import SchoolIcon from '@mui/icons-material/School'
import { Box, Card, CardContent, Link, Stack, Typography } from '@mui/material'
import type { ReactNode } from 'react'
import { Link as RouterLink } from 'react-router'
import { usePageTitle } from '../../lib/hooks'

interface Props {
  title: string
  subtitle?: ReactNode
  children: ReactNode
  footer?: ReactNode
  maxWidth?: number
}

/** Giriş, kayıt, şifre sıfırlama gibi oturum açmadan kullanılan sayfaların ortak çerçevesi. */
export function AuthCard({ title, subtitle, children, footer, maxWidth = 440 }: Props) {
  usePageTitle(title)

  return (
    <Box component="main" sx={{ minHeight: '100vh', display: 'flex', alignItems: 'center', justifyContent: 'center', p: 2 }}>
      <Box sx={{ width: '100%', maxWidth }}>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center', justifyContent: 'center', mb: 3 }}>
          <SchoolIcon color="primary" fontSize="large" />
          <Typography variant="h6" component="div">
            Öğrenci Danışman Sistemi
          </Typography>
        </Stack>
        <Card>
          <CardContent sx={{ p: { xs: 3, sm: 4 } }}>
            <Typography variant="h5" component="h1" gutterBottom>
              {title}
            </Typography>
            {subtitle && (
              <Typography variant="body2" color="text.secondary" sx={{ mb: 3 }}>
                {subtitle}
              </Typography>
            )}
            {children}
          </CardContent>
        </Card>
        {footer && <Box sx={{ mt: 2, textAlign: 'center' }}>{footer}</Box>}
        <Box sx={{ mt: 3, textAlign: 'center' }}>
          <Link component={RouterLink} to="/kvkk" variant="caption" color="text.secondary">
            KVKK aydınlatma metni
          </Link>
        </Box>
      </Box>
    </Box>
  )
}
