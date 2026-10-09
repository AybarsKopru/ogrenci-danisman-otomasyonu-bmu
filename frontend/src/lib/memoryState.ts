import { useCallback, useSyncExternalStore } from 'react'

/**
 * Sayfalar arasında korunan, yalnızca bellekte duran küçük durumlar (ör. öğrenci listesindeki arama metni).
 * Arama metni TC kimlik no olabileceği için adres çubuğuna, tarayıcı geçmişine veya tarayıcı depolamasına yazılmaz (KVKK).
 * Çıkış yapınca temizlenir.
 */
const store = new Map<string, string>()
const listeners = new Set<() => void>()

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function clearMemoryState() {
  store.clear()
  listeners.forEach((listener) => listener())
}

export function useMemoryState(key: string, initial = ''): [string, (value: string) => void] {
  const value = useSyncExternalStore(subscribe, () => store.get(key) ?? initial)
  const setValue = useCallback(
    (next: string) => {
      store.set(key, next)
      listeners.forEach((listener) => listener())
    },
    [key],
  )
  return [value, setValue]
}
