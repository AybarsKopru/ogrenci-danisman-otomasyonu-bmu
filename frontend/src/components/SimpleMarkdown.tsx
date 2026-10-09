import { Box, Typography } from '@mui/material'
import { alpha } from '@mui/material/styles'
import type { ReactNode } from 'react'

/**
 * KVKK aydınlatma metni gibi sunucudan gelen basit Markdown metnini gösterir: başlık (##), madde (-),
 * alıntı (>), kalın (**...**) ve kod (`...`). HTML olarak yorumlanmaz (dangerouslySetInnerHTML yok),
 * bu yüzden metne HTML/script eklense bile çalıştırılamaz.
 */
export function SimpleMarkdown({ text }: { text: string }) {
  return <Box sx={{ '& > *:first-of-type': { mt: 0 } }}>{parseBlocks(text)}</Box>
}

function parseBlocks(text: string): ReactNode[] {
  const blocks: ReactNode[] = []
  const lines = text.replace(/\r\n/g, '\n').split('\n')
  let paragraph: string[] = []
  let list: string[] = []
  let quote: string[] = []

  const flush = () => {
    if (paragraph.length) {
      blocks.push(
        <Typography key={blocks.length} variant="body2" component="p" sx={{ mt: 1.5 }}>
          {inline(paragraph.join(' '))}
        </Typography>,
      )
      paragraph = []
    }
    if (list.length) {
      blocks.push(
        <Box key={blocks.length} component="ul" sx={{ mt: 1.5, mb: 0, pl: 3, typography: 'body2' }}>
          {list.map((item, index) => (
            <li key={index}>{inline(item)}</li>
          ))}
        </Box>,
      )
      list = []
    }
    if (quote.length) {
      blocks.push(
        <Box key={blocks.length} sx={{ mt: 1.5, p: 1.5, borderLeft: 4, borderColor: 'warning.main', bgcolor: (t) => alpha(t.palette.warning.main, 0.08), typography: 'body2' }}>
          {inline(quote.join(' '))}
        </Box>,
      )
      quote = []
    }
  }

  for (const raw of lines) {
    const line = raw.trim()
    const heading = /^(#{1,6})\s+(.*)$/.exec(line)
    if (!line) {
      flush()
    } else if (heading) {
      flush()
      blocks.push(
        <Typography key={blocks.length} variant={heading[1].length <= 2 ? 'subtitle1' : 'subtitle2'} component="h2" sx={{ mt: 2.5, fontWeight: 600 }}>
          {inline(heading[2])}
        </Typography>,
      )
    } else if (/^[-*]\s+/.test(line)) {
      if (paragraph.length || quote.length) flush()
      list.push(line.replace(/^[-*]\s+/, ''))
    } else if (line.startsWith('>')) {
      if (paragraph.length || list.length) flush()
      quote.push(line.replace(/^>\s?/, ''))
    } else {
      if (list.length || quote.length) flush()
      paragraph.push(line)
    }
  }
  flush()
  return blocks
}

function inline(text: string): ReactNode[] {
  return text.split(/(\*\*[^*]+\*\*|`[^`]+`)/g).map((part, index) => {
    if (part.startsWith('**') && part.endsWith('**') && part.length > 4) return <strong key={index}>{part.slice(2, -2)}</strong>
    if (part.startsWith('`') && part.endsWith('`') && part.length > 2) return <code key={index}>{part.slice(1, -1)}</code>
    return part
  })
}
