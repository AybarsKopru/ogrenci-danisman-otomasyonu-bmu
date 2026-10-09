import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { authApi } from '../api/endpoints'
import { refreshSession, session } from '../api/http'
import type { AuthResponse, UserInfo } from '../api/types.gen'
import { clearMemoryState } from '../lib/memoryState'
import { AuthContext, type AuthContextValue, type AuthStatus } from './AuthContext'

const CHANNEL_NAME = 'ogrenci-danisman-oturum'

/**
 * Oturum durumu. Sayfa açılınca cookie'deki refresh token ile oturum geri yüklenir (access token yalnızca
 * bellekte olduğundan sayfa yenilenince kaybolur). Bir sekmede çıkış yapılınca diğer sekmeler de çıkış yapar.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [user, setUser] = useState<UserInfo | null>(null)
  const [sessionExpired, setSessionExpired] = useState(false)
  const [signedOut, setSignedOut] = useState(false)
  const [idleSignedOut, setIdleSignedOut] = useState(false)

  const clearLocalState = useCallback(() => {
    session.clear()
    queryClient.clear()
    clearMemoryState()
    setUser(null)
    setStatus('anonymous')
  }, [queryClient])

  useEffect(() => {
    const offRefreshed = session.onRefreshed((response) => {
      setUser(response.user)
      setStatus('authenticated')
      setSessionExpired(false)
      setSignedOut(false)
      setIdleSignedOut(false)
    })
    const offExpired = session.onExpired(() => {
      clearLocalState()
      setSessionExpired(true)
    })

    let active = true
    void refreshSession().then((response) => {
      if (active && !response) setStatus('anonymous')
    })

    return () => {
      active = false
      offRefreshed()
      offExpired()
    }
  }, [clearLocalState])

  // Sekmeler arası çıkış: bir sekmede çıkış yapılınca diğerlerindeki bilgiler de ekrandan kalkar
  useEffect(() => {
    if (typeof BroadcastChannel === 'undefined') return
    const channel = new BroadcastChannel(CHANNEL_NAME)
    channel.onmessage = (event: MessageEvent<string>) => {
      if (event.data === 'logout') {
        clearLocalState()
        setSignedOut(true)
      }
    }
    return () => channel.close()
  }, [clearLocalState])

  const login = useCallback(async (email: string, password: string) => {
    const response = await authApi.login({ email, password })
    session.apply(response)
    return response.user
  }, [])

  const logout = useCallback(async (reason?: 'idle') => {
    try {
      await authApi.logout()
    } catch {
      // Sunucuya ulaşılamasa da yerel oturum kapatılır
    }
    clearLocalState()
    setSessionExpired(false)
    setSignedOut(true)
    setIdleSignedOut(reason === 'idle')
    if (typeof BroadcastChannel !== 'undefined') {
      const channel = new BroadcastChannel(CHANNEL_NAME)
      channel.postMessage('logout')
      channel.close()
    }
  }, [clearLocalState])

  const applySession = useCallback((response: AuthResponse) => session.apply(response), [])

  const value = useMemo<AuthContextValue>(
    () => ({ status, user, sessionExpired, signedOut, idleSignedOut, login, logout, applySession }),
    [status, user, sessionExpired, signedOut, idleSignedOut, login, logout, applySession],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
