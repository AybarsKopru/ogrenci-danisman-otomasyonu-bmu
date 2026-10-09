import { createContext, useContext } from 'react'
import type { AuthResponse, UserInfo } from '../api/types.gen'

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous'

export interface AuthContextValue {
  status: AuthStatus
  user: UserInfo | null
  /** Oturum kendiliğinden sona erdiyse (süre doldu, hesap pasifleşti...) giriş sayfasında bilgi verilir. */
  sessionExpired: boolean
  /** Kullanıcı bilerek çıkış yaptı (bu sekmede veya başka sekmede): giriş sayfası önceki sayfaya dönüş adresi tutmaz */
  signedOut: boolean
  /** Oturum, uzun süre işlem yapılmadığı için kapatıldı (giriş sayfasında bilgi verilir) */
  idleSignedOut: boolean
  login: (email: string, password: string) => Promise<UserInfo>
  logout: (reason?: 'idle') => Promise<void>
  /** Şifre değiştirme / davet kabulünden dönen yeni oturumu uygular. */
  applySession: (response: AuthResponse) => void
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth, AuthProvider içinde kullanılmalı.')
  return context
}

/** Giriş yapmış kullanıcı (yalnızca korumalı sayfalarda kullanılır). */
export function useCurrentUser(): UserInfo {
  const { user } = useAuth()
  if (!user) throw new Error('Bu sayfa giriş gerektirir.')
  return user
}
