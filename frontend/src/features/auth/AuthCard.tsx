import CheckCircleOutline from '@mui/icons-material/CheckCircleOutlineOutlined'
import { Box, Card, CardContent, Link, Stack, Typography } from '@mui/material'
import type { ReactNode } from 'react'
import { Link as RouterLink } from 'react-router'
import { BrandMark } from '../../components/BrandMark'
import { usePageTitle } from '../../lib/hooks'

interface Props {
  title: string
  subtitle?: ReactNode
  children: ReactNode
  footer?: ReactNode
  maxWidth?: number
}

const YEAR = new Date().getFullYear()
const GRADIENT = 'linear-gradient(145deg, #172554 0%, #1e3a8a 45%, #1d4ed8 100%)'

const highlights = [
  'Kişisel veriler şifreli saklanır, her erişim kayıt altına alınır (KVKK).',
  'Herkes yalnızca yetkili olduğu bilgileri görür.',
  'Danışman notları yalnızca öğrencinin danışmanına açıktır.',
]

/**
 * Giriş, kayıt, şifre sıfırlama gibi oturum açmadan kullanılan sayfaların çerçevesi.
 * Dar formlarda geniş ekranda solda tanıtım paneli; geniş formlarda (kayıt) üstte renkli şerit ve ortalanmış kart.
 */
export function AuthCard({ title, subtitle, children, footer, maxWidth = 440 }: Props) {
  usePageTitle(title)
  const heading = (
    <>
      <Typography variant="h5" component="h1" sx={{ mb: subtitle ? 0.75 : 2.5 }}>
        {title}
      </Typography>
      {subtitle && (
        <Typography variant="body2" color="text.secondary" sx={{ mb: 3 }}>
          {subtitle}
        </Typography>
      )}
    </>
  )
  const legal = (
    <Box sx={{ mt: 3, textAlign: 'center' }}>
      <Link component={RouterLink} to="/kvkk" variant="caption" color="text.secondary">
        KVKK aydınlatma metni
      </Link>
    </Box>
  )

  if (maxWidth > 600) {
    return (
      <Box component="main" sx={{ minHeight: '100vh', position: 'relative' }}>
        <Box aria-hidden sx={{ position: 'absolute', inset: 0, height: 260, background: GRADIENT }} />
        <Box sx={{ position: 'relative', maxWidth, mx: 'auto', px: 2, pt: { xs: 3, sm: 5 }, pb: 6 }}>
          <Box sx={{ mb: 3 }}>
            <Box component={RouterLink} to="/giris" sx={{ textDecoration: 'none', display: 'inline-block' }} aria-label="Giriş sayfası">
              <BrandMark inverted />
            </Box>
          </Box>
          <Card sx={{ boxShadow: '0 20px 45px rgba(15, 23, 42, 0.18)' }}>
            <CardContent sx={{ p: { xs: 3, sm: 4.5 } }}>
              {heading}
              {children}
            </CardContent>
          </Card>
          {footer && <Box sx={{ mt: 2.5, textAlign: 'center' }}>{footer}</Box>}
          {legal}
        </Box>
      </Box>
    )
  }

  return (
    <Box component="main" sx={{ minHeight: '100vh', display: 'flex', bgcolor: { xs: 'background.default', md: 'background.paper' } }}>
      <Box
        sx={{
          display: { xs: 'none', md: 'flex' },
          flexDirection: 'column',
          justifyContent: 'space-between',
          width: '44%',
          maxWidth: 620,
          p: 6,
          color: '#ffffff',
          background: GRADIENT,
          position: 'relative',
          overflow: 'hidden',
        }}
      >
        <Box aria-hidden sx={{ position: 'absolute', width: 420, height: 420, borderRadius: '50%', bgcolor: 'rgba(255,255,255,0.05)', top: -140, right: -160 }} />
        <Box aria-hidden sx={{ position: 'absolute', width: 300, height: 300, borderRadius: '50%', bgcolor: 'rgba(255,255,255,0.05)', bottom: -120, left: -80 }} />
        <Box sx={{ position: 'relative' }}>
          <BrandMark inverted size={40} />
        </Box>
        <Box sx={{ position: 'relative', maxWidth: 440 }}>
          <Typography variant="h4" component="p" sx={{ color: '#ffffff', mb: 2, lineHeight: 1.2 }}>
            Danışmanlık süreçleri tek yerde, güvenle.
          </Typography>
          <Typography sx={{ color: '#dbeafe', mb: 4 }}>
            Öğrenci kayıtları, danışman atamaları ve görüşme notları; okulun öğrenci bilgi sistemiyle uyumlu ve kişisel verilerin korunmasına
            uygun şekilde yönetilir.
          </Typography>
          <Stack component="ul" spacing={1.5} sx={{ m: 0, p: 0, listStyle: 'none' }}>
            {highlights.map((text) => (
              <Stack key={text} component="li" direction="row" spacing={1.25} sx={{ alignItems: 'flex-start' }}>
                <CheckCircleOutline sx={{ color: '#93c5fd', fontSize: 20, mt: '1px' }} />
                <Typography variant="body2" sx={{ color: '#e0e7ff' }}>
                  {text}
                </Typography>
              </Stack>
            ))}
          </Stack>
        </Box>
        <Typography variant="caption" sx={{ position: 'relative', color: '#bfdbfe' }}>
          © {YEAR} Öğrenci Danışman Otomasyon Sistemi
        </Typography>
      </Box>

      <Box sx={{ flexGrow: 1, display: 'flex', alignItems: 'center', justifyContent: 'center', p: { xs: 2, sm: 4 } }}>
        <Box sx={{ width: '100%', maxWidth }}>
          <Box sx={{ display: { xs: 'flex', md: 'none' }, justifyContent: 'center', mb: 3 }}>
            <BrandMark />
          </Box>
          <Card sx={{ border: { md: 'none' }, boxShadow: { md: 'none' }, bgcolor: 'background.paper' }}>
            <CardContent sx={{ p: { xs: 3, sm: 4, md: 0 } }}>
              {heading}
              {children}
            </CardContent>
          </Card>
          {footer && <Box sx={{ mt: 3, textAlign: 'center' }}>{footer}</Box>}
          {legal}
        </Box>
      </Box>
    </Box>
  )
}
