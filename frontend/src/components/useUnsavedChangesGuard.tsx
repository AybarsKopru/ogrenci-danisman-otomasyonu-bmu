import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle } from '@mui/material'
import { useCallback, useEffect, useRef } from 'react'
import { useBlocker } from 'react-router'

/**
 * Kaydedilmemiş değişiklik varken sayfadan ayrılmak isteyen kullanıcıya sorar (uygulama içi geçişlerde
 * pencere, sekme kapatma/yenilemede tarayıcının kendi uyarısı). Başarılı kayıttan sonra yönlendirmeden
 * önce allowNavigation() çağrılır.
 */
export function useUnsavedChangesGuard(isDirty: boolean) {
  const dirty = useRef(isDirty)
  const bypass = useRef(false)

  useEffect(() => {
    dirty.current = isDirty
    if (isDirty) bypass.current = false
  }, [isDirty])

  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) => dirty.current && !bypass.current && currentLocation.pathname !== nextLocation.pathname,
  )

  useEffect(() => {
    if (!isDirty) return
    const handler = (event: BeforeUnloadEvent) => {
      event.preventDefault()
    }
    window.addEventListener('beforeunload', handler)
    return () => window.removeEventListener('beforeunload', handler)
  }, [isDirty])

  const allowNavigation = useCallback(() => {
    bypass.current = true
  }, [])

  const dialog = (
    <Dialog open={blocker.state === 'blocked'} onClose={() => blocker.reset?.()}>
      <DialogTitle>Kaydedilmemiş değişiklikler var</DialogTitle>
      <DialogContent>
        <DialogContentText>Bu sayfadan ayrılırsanız yaptığınız değişiklikler kaybolacak.</DialogContentText>
      </DialogContent>
      <DialogActions>
        <Button onClick={() => blocker.reset?.()}>Sayfada kal</Button>
        <Button color="error" onClick={() => blocker.proceed?.()}>
          Değişiklikleri at ve çık
        </Button>
      </DialogActions>
    </Dialog>
  )

  return { dialog, allowNavigation }
}
