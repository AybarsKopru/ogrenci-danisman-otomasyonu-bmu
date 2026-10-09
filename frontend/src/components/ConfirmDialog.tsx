import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, type ButtonProps } from '@mui/material'
import type { ReactNode } from 'react'
import { ErrorAlert } from './ErrorAlert'

interface Props {
  open: boolean
  title: string
  children: ReactNode
  confirmLabel: string
  confirmColor?: ButtonProps['color']
  loading?: boolean
  error?: unknown
  onConfirm: () => void
  onClose: () => void
}

/** "Emin misiniz?" penceresi. Geri alınamayan veya başkasını etkileyen işlemlerden önce gösterilir. */
export function ConfirmDialog({ open, title, children, confirmLabel, confirmColor = 'primary', loading, error, onConfirm, onClose }: Props) {
  return (
    <Dialog open={open} onClose={loading ? undefined : onClose} maxWidth="xs" fullWidth>
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        {typeof children === 'string' ? <DialogContentText>{children}</DialogContentText> : children}
        {error ? <ErrorAlert error={error} sx={{ mt: 2 }} /> : null}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={loading}>
          Vazgeç
        </Button>
        <Button variant="contained" color={confirmColor} onClick={onConfirm} loading={loading}>
          {confirmLabel}
        </Button>
      </DialogActions>
    </Dialog>
  )
}
