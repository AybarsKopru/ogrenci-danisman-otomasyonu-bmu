import { Box, ButtonBase, Card, Stack, Tooltip, Typography } from '@mui/material'
import { alpha } from '@mui/material/styles'
import type { ReactNode } from 'react'
import { Link as RouterLink } from 'react-router'
import { formatNumber } from '../lib/format'

interface StatTileProps {
  label: string
  value: number | string
  /** Değerin altında kısa açıklama */
  caption?: ReactNode
  /** Dikkat gerektiren durum (ör. onay bekleyen kayıt): ikon + metinle birlikte gösterilir, yalnız renkle değil */
  status?: { icon: ReactNode; text: string; color: 'warning.main' | 'error.main' | 'success.main' }
  /** Tıklanınca açılacak sayfa (ör. ilgili filtreli liste) */
  to?: string
  /** Tıklanınca çalışacak işlem (ör. tabloyu filtrele) */
  onClick?: () => void
  selected?: boolean
}

/** Tek bir sayı ve etiketi (KPI kutucuğu). Değer büyük ve okunaklı; durum bilgisi ikon + metinle verilir. */
export function StatTile({ label, value, caption, status, to, onClick, selected }: StatTileProps) {
  const content = (
    <Box sx={{ p: 2, width: '100%', textAlign: 'left' }}>
      <Typography variant="body2" color="text.secondary">
        {label}
      </Typography>
      <Typography variant="h4" component="div" sx={{ fontWeight: 600, mt: 0.5, lineHeight: 1.2 }}>
        {typeof value === 'number' ? formatNumber(value) : value}
      </Typography>
      {status && (
        <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center', mt: 0.5, color: status.color, '& svg': { fontSize: 16 } }}>
          {status.icon}
          <Typography variant="caption" sx={{ color: 'text.primary' }}>
            {status.text}
          </Typography>
        </Stack>
      )}
      {caption && (
        <Typography variant="caption" color="text.secondary" component="div" sx={{ mt: 0.5 }}>
          {caption}
        </Typography>
      )}
    </Box>
  )

  const interactive = to || onClick
  return (
    <Card
      sx={{
        height: '100%',
        display: 'flex',
        borderColor: selected ? 'primary.main' : undefined,
        boxShadow: selected ? (t) => `inset 0 0 0 1px ${t.palette.primary.main}` : undefined,
      }}
    >
      {interactive ? (
        <ButtonBase
          {...(to ? { component: RouterLink, to } : { onClick })}
          aria-pressed={onClick ? !!selected : undefined}
          sx={{ display: 'flex', alignItems: 'stretch', width: '100%', '&:hover': { bgcolor: 'action.hover' } }}
        >
          {content}
        </ButtonBase>
      ) : (
        content
      )}
    </Card>
  )
}

interface MeterRowProps {
  label: ReactNode
  value: number
  /** Çubuğun tam dolu olduğu değer (ör. toplam veya en yüksek değer) */
  max: number
  detail?: string
}

/**
 * Oran çubuğu: tek renk tonu; dolu kısım ana renk, boş kısım aynı rengin açık tonu.
 * Sayı her zaman metin olarak da yazılır (renk tek başına bilgi taşımaz).
 */
export function MeterRow({ label, value, max, detail }: MeterRowProps) {
  const ratio = max > 0 ? Math.min(1, value / max) : 0
  return (
    <Box>
      <Stack direction="row" spacing={1} sx={{ justifyContent: 'space-between', alignItems: 'baseline', mb: 0.5 }}>
        <Typography variant="body2" sx={{ minWidth: 0, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
          {label}
        </Typography>
        <Typography variant="body2" sx={{ fontWeight: 600, fontVariantNumeric: 'tabular-nums', flexShrink: 0 }}>
          {formatNumber(value)}
          {detail && (
            <Typography component="span" variant="caption" color="text.secondary" sx={{ ml: 0.5, fontWeight: 400 }}>
              {detail}
            </Typography>
          )}
        </Typography>
      </Stack>
      <Tooltip title={`${formatNumber(value)} / ${formatNumber(max)}`} placement="top">
        <Box role="meter" aria-valuemin={0} aria-valuemax={max} aria-valuenow={value} sx={{ py: 0.5 }}>
          <Box sx={{ height: 8, borderRadius: 4, bgcolor: (t) => alpha(t.palette.primary.main, 0.12), overflow: 'hidden' }}>
            <Box sx={{ height: '100%', width: `${ratio * 100}%`, borderRadius: 4, bgcolor: 'primary.main', minWidth: value > 0 ? 4 : 0 }} />
          </Box>
        </Box>
      </Tooltip>
    </Box>
  )
}
