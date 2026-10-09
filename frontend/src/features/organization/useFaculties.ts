import { useQuery } from '@tanstack/react-query'
import { publicApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'

/** Fakülte ve bölüm listesi (seçim kutuları için). Pasif kayıtları yalnızca Admin isteyebilir. */
export function useFaculties(includeInactive = false) {
  return useQuery({
    queryKey: queryKeys.faculties(includeInactive),
    queryFn: () => publicApi.faculties(includeInactive),
    staleTime: 5 * 60_000,
  })
}
