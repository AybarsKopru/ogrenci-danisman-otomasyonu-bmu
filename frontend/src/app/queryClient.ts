import { QueryClient } from '@tanstack/react-query'
import { isApiError } from '../api/http'

/**
 * Sunucu verisi önbelleği. Yalnızca bellekte tutulur (tarayıcı depolamasına yazılmaz); çıkışta temizlenir.
 * Yalnızca ağ ve sunucu (5xx) hataları yeniden denenir; yetki/doğrulama hataları denenmez.
 */
export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: false,
        retry: (failureCount, error) => failureCount < 2 && isApiError(error) && (error.status === 0 || error.status >= 500),
      },
      mutations: { retry: false },
    },
  })
}
