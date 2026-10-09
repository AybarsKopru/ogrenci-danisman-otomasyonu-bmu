import { Alert, AlertTitle, Box, Button } from '@mui/material'
import { isApiError } from '../api/http'
import { ErrorAlert } from './ErrorAlert'

interface Props {
  error: unknown
  /** Formda alanı bulunmayan doğrulama mesajları */
  unmapped?: string[]
  /** Eşzamanlı düzenleme çakışmasında kaydın güncel halini yükler */
  onReload?: () => void
}

/**
 * Form gönderimi hatası. Kayıt bu arada başkası tarafından değiştirildiyse (409 concurrency.conflict)
 * sessizce üzerine yazılmaz; kullanıcıya güncel hali yükleme seçeneği sunulur.
 */
export function MutationErrorAlert({ error, unmapped = [], onReload }: Props) {
  if (!error) return null

  if (isApiError(error) && error.code === 'concurrency.conflict') {
    return (
      <Alert
        severity="warning"
        action={
          onReload ? (
            <Button color="inherit" size="small" onClick={onReload}>
              Güncel hali yükle
            </Button>
          ) : undefined
        }
      >
        <AlertTitle>Kayıt bu arada değişti</AlertTitle>
        {error.detail} Güncel hali yüklediğinizde bu formdaki değişiklikleriniz silinir; gerekirse önce not alın.
      </Alert>
    )
  }

  return (
    <ErrorAlert error={error}>
      {unmapped.length > 0 && (
        <Box component="ul" sx={{ m: 0, mt: 0.5, pl: 2 }}>
          {unmapped.map((message) => (
            <li key={message}>{message}</li>
          ))}
        </Box>
      )}
    </ErrorAlert>
  )
}
