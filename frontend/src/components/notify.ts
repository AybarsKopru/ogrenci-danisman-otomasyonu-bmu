import { createContext, useContext } from 'react'

export interface Notifier {
  success: (message: string) => void
  error: (message: string) => void
  info: (message: string) => void
}

export const NotificationContext = createContext<Notifier | null>(null)

/** Ekranın altında kısa süre görünen bildirim gösterir: notify.success('Kaydedildi') */
export function useNotify() {
  const context = useContext(NotificationContext)
  if (!context) throw new Error('useNotify, NotificationProvider içinde kullanılmalı.')
  return context
}
