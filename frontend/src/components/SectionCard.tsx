import { Box, Card, CardContent, Divider, Stack, Typography } from '@mui/material'
import type { ReactNode } from 'react'

interface Props {
  title: string
  subtitle?: ReactNode
  action?: ReactNode
  children: ReactNode
}

/** Başlıklı içerik kartı (öğrenci detayındaki "Kimlik bilgileri" gibi bölümler). */
export function SectionCard({ title, subtitle, action, children }: Props) {
  return (
    <Card component="section" aria-label={title}>
      <Stack direction="row" spacing={2} sx={{ px: 2.5, py: 1.5, alignItems: 'center', justifyContent: 'space-between', minHeight: 56 }}>
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="subtitle1" component="h2" sx={{ fontWeight: 600 }}>
            {title}
          </Typography>
          {subtitle && (
            <Typography variant="caption" color="text.secondary" component="div">
              {subtitle}
            </Typography>
          )}
        </Box>
        {action}
      </Stack>
      <Divider />
      <CardContent sx={{ p: 2.5, '&:last-child': { pb: 2.5 } }}>{children}</CardContent>
    </Card>
  )
}
