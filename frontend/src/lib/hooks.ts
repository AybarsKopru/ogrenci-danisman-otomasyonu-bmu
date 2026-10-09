import { useEffect, useState } from 'react'

const APP_NAME = 'Öğrenci Danışman Sistemi'

/** Tarayıcı sekmesindeki başlık: "Öğrenciler · Öğrenci Danışman Sistemi" */
export function usePageTitle(title: string) {
  useEffect(() => {
    document.title = title ? `${title} · ${APP_NAME}` : APP_NAME
  }, [title])
}

/** Değer değiştikten belirli bir süre sonra güncellenir (arama kutusu her tuşta istek atmasın). */
export function useDebouncedValue<T>(value: T, delayMs = 400): T {
  const [debounced, setDebounced] = useState(value)
  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delayMs)
    return () => clearTimeout(timer)
  }, [value, delayMs])
  return debounced
}

/** Tarayıcıya dosya indirtir (Excel/PDF). */
export function saveFile(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  document.body.appendChild(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
