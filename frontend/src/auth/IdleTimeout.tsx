import TimerOutlined from '@mui/icons-material/TimerOutlined'
import { Box, Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, Stack } from '@mui/material'
import { useCallback, useEffect, useRef, useState } from 'react'
import { useAuth } from './AuthContext'

/** Hareketsizlik süresi (dakika). Derleme sırasında VITE_IDLE_TIMEOUT_MINUTES ile değiştirilebilir. */
const IDLE_MINUTES = Number(import.meta.env.VITE_IDLE_TIMEOUT_MINUTES) || 30
const IDLE_TIMEOUT_MS = IDLE_MINUTES * 60_000
/** Oturum kapanmadan bu kadar önce uyarı gösterilir */
const IDLE_WARNING_MS = 60_000

const CHANNEL_NAME = 'ogrenci-danisman-etkinlik'
const ACTIVITY_EVENTS = ['pointerdown', 'keydown', 'wheel', 'touchstart', 'mousemove'] as const
/** Etkinlik en fazla bu sıklıkla kaydedilir/diğer sekmelere bildirilir */
const ACTIVITY_THROTTLE_MS = 5_000

/**
 * Hareketsizlikte otomatik çıkış (ortak bilgisayarlarda oturumun açık kalmasına karşı). Kullanıcı bir süre işlem
 * yapmazsa önce uyarı gösterilir, ardından oturum kapatılır (refresh token sunucuda da iptal edilir).
 * Açık sekmelerin hepsindeki etkinlik sayılır: başka sekmede çalışan kullanıcı bu sekmeden atılmaz.
 */
export function IdleTimeout() {
  const { logout } = useAuth()
  const lastActivity = useRef(0)
  const lastBroadcast = useRef(0)
  const [remainingMs, setRemainingMs] = useState<number | null>(null)
  const warningVisible = remainingMs !== null

  const markActive = useCallback((at = Date.now(), broadcast = true, channel?: BroadcastChannel) => {
    lastActivity.current = Math.max(lastActivity.current, at)
    if (broadcast && channel && at - lastBroadcast.current >= ACTIVITY_THROTTLE_MS) {
      lastBroadcast.current = at
      channel.postMessage(at)
    }
  }, [])

  const channelRef = useRef<BroadcastChannel | null>(null)

  // Süre, bu bileşen (oturum açık ekran) yüklendiği andan itibaren sayılır
  useEffect(() => {
    lastActivity.current = Date.now()
  }, [])

  useEffect(() => {
    const channel = typeof BroadcastChannel !== 'undefined' ? new BroadcastChannel(CHANNEL_NAME) : null
    channelRef.current = channel
    if (channel) {
      channel.onmessage = (event: MessageEvent<number>) => {
        if (typeof event.data === 'number') markActive(event.data, false)
      }
    }
    return () => {
      channel?.close()
      channelRef.current = null
    }
  }, [markActive])

  // Uyarı görünürken fare hareketi gibi kendiliğinden olaylar oturumu uzatmaz; kullanıcı açıkça "devam" demeli
  useEffect(() => {
    if (warningVisible) return
    const onActivity = () => markActive(Date.now(), true, channelRef.current ?? undefined)
    ACTIVITY_EVENTS.forEach((name) => window.addEventListener(name, onActivity, { passive: true }))
    return () => ACTIVITY_EVENTS.forEach((name) => window.removeEventListener(name, onActivity))
  }, [warningVisible, markActive])

  useEffect(() => {
    const timer = window.setInterval(() => {
      const remaining = lastActivity.current + IDLE_TIMEOUT_MS - Date.now()
      if (remaining <= 0) {
        window.clearInterval(timer)
        void logout('idle')
      } else {
        setRemainingMs(remaining <= IDLE_WARNING_MS ? remaining : null)
      }
    }, 1_000)
    return () => window.clearInterval(timer)
  }, [logout])

  const stayActive = () => {
    markActive(Date.now(), true, channelRef.current ?? undefined)
    setRemainingMs(null)
  }

  const seconds = Math.max(0, Math.ceil((remainingMs ?? 0) / 1000))

  return (
    <Dialog open={warningVisible} maxWidth="xs" fullWidth aria-labelledby="idle-title">
      <DialogTitle id="idle-title">
        <Stack direction="row" spacing={1.25} sx={{ alignItems: 'center' }}>
          <Box sx={{ display: 'grid', placeItems: 'center', width: 36, height: 36, borderRadius: 2, bgcolor: '#fef3c7', color: '#92400e' }}>
            <TimerOutlined fontSize="small" />
          </Box>
          <span>Oturumunuz kapanmak üzere</span>
        </Stack>
      </DialogTitle>
      <DialogContent>
        <DialogContentText>
          Bir süredir işlem yapmadınız. Güvenliğiniz için oturumunuz <strong>{seconds} saniye</strong> içinde kapatılacak.
        </DialogContentText>
      </DialogContent>
      <DialogActions>
        <Button onClick={() => void logout()}>Çıkış yap</Button>
        <Button variant="contained" onClick={stayActive} autoFocus>
          Oturumu açık tut
        </Button>
      </DialogActions>
    </Dialog>
  )
}
