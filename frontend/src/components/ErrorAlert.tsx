import { Alert, AlertTitle, Button, Typography, type AlertProps } from '@mui/material'
import type { ReactNode } from 'react'
import { errorMessage, isApiError } from '../api/http'

interface Props extends Omit<AlertProps, 'children'> {
  error: unknown
  title?: string
  onRetry?: () => void
  children?: ReactNode
}

/** API hatasını kullanıcıya gösterir. Destek kodu (traceId) sunucu loglarında ilgili isteği bulmak içindir. */
export function ErrorAlert({ error, title, onRetry, children, ...props }: Props) {
  const message = errorMessage(error)
  const traceId = isApiError(error) ? error.traceId : undefined

  return (
    <Alert
      severity="error"
      action={
        onRetry ? (
          <Button color="inherit" size="small" onClick={onRetry}>
            Tekrar dene
          </Button>
        ) : undefined
      }
      {...props}
    >
      {title && <AlertTitle>{title}</AlertTitle>}
      {message}
      {children}
      {traceId && (
        <Typography variant="caption" component="div" sx={{ mt: 0.5, opacity: 0.8 }}>
          Destek kodu: {traceId}
        </Typography>
      )}
    </Alert>
  )
}
