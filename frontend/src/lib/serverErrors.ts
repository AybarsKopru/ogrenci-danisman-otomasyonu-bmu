import type { FieldValues, Path, UseFormGetValues, UseFormSetError } from 'react-hook-form'
import { isApiError } from '../api/http'

/** API'nin alan yolu → form alan yolu: "contact.guardians[0].phone" → "contact.guardians.0.phone" */
export function toFormPath(apiPath: string) {
  return apiPath.replace(/\[(\d+)\]/g, '.$1')
}

/**
 * Backend'in alan bazlı doğrulama hatalarını (400 errors) form alanlarının altına yazar.
 * Formda karşılığı olmayan hatalar (ör. "body") geri döndürülür; formun üstünde gösterilir.
 */
export function applyServerErrors<T extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<T>,
  getValues: UseFormGetValues<T>,
): string[] {
  if (!isApiError(error)) return []

  const unmapped: string[] = []
  let focused = false
  for (const [apiPath, messages] of Object.entries(error.fieldErrors)) {
    const path = toFormPath(apiPath) as Path<T>
    const message = messages.join(' ')
    if (apiPath && getValues(path) !== undefined) {
      setError(path, { type: 'server', message }, { shouldFocus: !focused })
      focused = true
    } else {
      unmapped.push(message)
    }
  }
  return unmapped
}
