import { Box, Typography } from '@mui/material'
import type { ReactNode } from 'react'

export interface DetailItem {
  label: string
  value: ReactNode
  /** Satırın tamamını kaplasın (uzun metinler için) */
  wide?: boolean
}

/**
 * Etiket–değer listesi (öğrenci detayı gibi salt okunur bilgiler). Etiket küçük, büyük harfli ve soluk;
 * değer koyu ve kalın yazılır: göz önce değeri görür, etiket ile değer birbirine karışmaz.
 */
export function DetailList({ items }: { items: DetailItem[] }) {
  return (
    <Box
      component="dl"
      // Sütun sayısı ekrana değil kartın genişliğine göre belirlenir (dar yan kartlarda tek sütun)
      sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(min(100%, 190px), 1fr))', columnGap: 3, rowGap: 2.25, m: 0 }}
    >
      {items.map((item) => (
        <Box key={item.label} sx={{ gridColumn: item.wide ? '1 / -1' : undefined, minWidth: 0 }}>
          <Typography component="dt" variant="overline" sx={{ display: 'block', textTransform: 'uppercase' }}>
            {item.label}
          </Typography>
          <Typography
            component="dd"
            variant="body2"
            sx={{ m: 0, mt: 0.25, fontWeight: 500, color: 'text.primary', overflowWrap: 'anywhere', whiteSpace: 'pre-wrap' }}
          >
            {item.value === null || item.value === undefined || item.value === '' ? (
              <Box component="span" sx={{ color: 'text.disabled', fontWeight: 400 }}>
                —
              </Box>
            ) : (
              item.value
            )}
          </Typography>
        </Box>
      ))}
    </Box>
  )
}
