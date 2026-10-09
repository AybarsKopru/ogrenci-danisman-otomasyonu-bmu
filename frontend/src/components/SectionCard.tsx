import { Box, Card, CardContent, Divider, Stack, Typography } from '@mui/material'
import type { ReactNode } from 'react'

interface Props {
  title: string
  subtitle?: ReactNode
  action?: ReactNode
  /** Başlığın solundaki simge */
  icon?: ReactNode
  children: ReactNode
}

/** Başlıklı içerik kartı (öğrenci detayındaki "Kimlik bilgileri" gibi bölümler). */
export function SectionCard({ title, subtitle, action, icon, children }: Props) {
  return (
    <Card component="section" aria-label={title}>
      <Stack direction="row" spacing={1.5} sx={{ px: 2.5, py: 1.75, alignItems: 'center', justifyContent: 'space-between', minHeight: 60 }}>
        <Stack direction="row" spacing={1.25} sx={{ alignItems: 'center', minWidth: 0 }}>
          {icon ? (
            <Box
              aria-hidden
              sx={{
                width: 32,
                height: 32,
                borderRadius: 2,
                display: 'grid',
                placeItems: 'center',
                bgcolor: '#dbeafe',
                color: '#1d4ed8',
                flexShrink: 0,
                '& svg': { fontSize: 18 },
              }}
            >
              {icon}
            </Box>
          ) : (
            <Box aria-hidden sx={{ width: 4, height: 18, borderRadius: 2, bgcolor: 'primary.main', flexShrink: 0 }} />
          )}
          <Box sx={{ minWidth: 0 }}>
            <Typography variant="subtitle1" component="h2" sx={{ fontWeight: 650, color: 'text.primary', lineHeight: 1.3 }}>
              {title}
            </Typography>
            {subtitle && (
              <Typography variant="caption" color="text.secondary" component="div">
                {subtitle}
              </Typography>
            )}
          </Box>
        </Stack>
        {action}
      </Stack>
      <Divider />
      <CardContent sx={{ p: 2.5, '&:last-child': { pb: 2.5 } }}>{children}</CardContent>
    </Card>
  )
}
