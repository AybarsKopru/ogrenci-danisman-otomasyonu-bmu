import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'
import { session } from '../api/http'
import { clearMemoryState } from '../lib/memoryState'

// jsdom'da olmayan tarayıcı API'leri
window.scrollTo = vi.fn() as unknown as typeof window.scrollTo
// Ekran genişliği sorguları: testler masaüstü düzeninde çalışır (sol menü görünür)
window.matchMedia = (query: string) =>
  ({
    matches: /min-width/.test(query),
    media: query,
    onchange: null,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
    dispatchEvent: () => false,
  }) as MediaQueryList

afterEach(() => {
  cleanup()
  session.clear()
  clearMemoryState()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})
