import Alert, { type AlertColor } from '@mui/material/Alert'
import Snackbar from '@mui/material/Snackbar'
import { useCallback, useMemo, useState, type ReactNode } from 'react'
import { NotificationContext, type Notifier } from './notify'

interface Notification {
  id: number
  message: string
  severity: AlertColor
}

export function NotificationProvider({ children }: { children: ReactNode }) {
  const [current, setCurrent] = useState<Notification | null>(null)
  const [open, setOpen] = useState(false)

  const show = useCallback((message: string, severity: AlertColor) => {
    setCurrent({ id: Date.now(), message, severity })
    setOpen(true)
  }, [])

  const notifier = useMemo<Notifier>(
    () => ({
      success: (message) => show(message, 'success'),
      error: (message) => show(message, 'error'),
      info: (message) => show(message, 'info'),
    }),
    [show],
  )

  return (
    <NotificationContext.Provider value={notifier}>
      {children}
      <Snackbar
        key={current?.id}
        open={open}
        autoHideDuration={current?.severity === 'error' ? 8000 : 4000}
        onClose={(_, reason) => reason !== 'clickaway' && setOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      >
        <Alert severity={current?.severity ?? 'info'} variant="filled" onClose={() => setOpen(false)} sx={{ width: '100%' }}>
          {current?.message}
        </Alert>
      </Snackbar>
    </NotificationContext.Provider>
  )
}
