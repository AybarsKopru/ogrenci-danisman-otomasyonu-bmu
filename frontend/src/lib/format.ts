/** Tarih ve telefon gösterimi. Sunucu saatleri UTC gelir; her zaman Türkiye saatiyle gösterilir. */

const TIME_ZONE = 'Europe/Istanbul'

const dateTimeFormatter = new Intl.DateTimeFormat('tr-TR', {
  timeZone: TIME_ZONE,
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

const timeFormatter = new Intl.DateTimeFormat('tr-TR', { timeZone: TIME_ZONE, hour: '2-digit', minute: '2-digit' })

/** "2026-10-09T08:24:37Z" → "09.10.2026 11:24" */
export function formatDateTime(value: string | null | undefined) {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : dateTimeFormatter.format(date)
}

export function formatTime(value: string | null | undefined) {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : timeFormatter.format(date)
}

/** Yalnızca tarih ("2004-05-17") → "17.05.2004". Saat dilimi dönüşümü yapılmaz (gün kaymaz). */
export function formatDate(value: string | null | undefined) {
  if (!value) return '—'
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value)
  return match ? `${match[3]}.${match[2]}.${match[1]}` : value
}

/** Bugünün tarihi (Türkiye saatiyle) "YYYY-MM-DD" biçiminde; tarih alanlarının sınırları için. */
export function todayIso() {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' }).format(
    new Date(),
  )
  return parts
}

/** "YYYY-MM-DD" tarihine yıl ekler (negatif değer geçmişe gider). */
export function addYears(isoDate: string, years: number) {
  const [year, month, day] = isoDate.split('-').map(Number)
  const date = new Date(Date.UTC(year + years, month - 1, day))
  return date.toISOString().slice(0, 10)
}

/** "+905321234567" → "0532 123 45 67"; yabancı numaralar olduğu gibi gösterilir. */
export function formatPhone(value: string | null | undefined) {
  if (!value) return '—'
  const match = /^\+90(\d{3})(\d{3})(\d{2})(\d{2})$/.exec(value)
  return match ? `0${match[1]} ${match[2]} ${match[3]} ${match[4]}` : value
}

export function formatNumber(value: number, fractionDigits = 0) {
  return new Intl.NumberFormat('tr-TR', { maximumFractionDigits: fractionDigits }).format(value)
}
