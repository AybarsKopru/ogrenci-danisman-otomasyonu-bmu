import { Navigate, Outlet, useLocation, useSearchParams } from 'react-router'
import { ForbiddenPage } from '../components/StatePages'
import { PageLoader } from '../components/PageLoader'
import { useAuth } from './AuthContext'
import { hasAnyRole, homePathFor, safeRedirectPath } from './roles'

/**
 * Giriş gerektiren sayfalar. Giriş yapılmamışsa giriş sayfasına (dönüş adresiyle) yönlendirir; ilk girişte
 * şifre değiştirmesi gereken kullanıcı şifresini değiştirene kadar başka sayfaya geçemez (backend de reddeder).
 */
export function RequireAuth() {
  const { status, user, signedOut } = useAuth()
  const location = useLocation()

  if (status === 'loading') return <PageLoader fullScreen />
  if (!user) {
    const returnTo = `${location.pathname}${location.search}`
    const query = returnTo === '/' || signedOut ? '' : `?devam=${encodeURIComponent(returnTo)}`
    return <Navigate to={`/giris${query}`} replace />
  }
  if (user.mustChangePassword && location.pathname !== '/sifre-degistir') {
    return <Navigate to="/sifre-degistir" replace />
  }
  return <Outlet />
}

/** Yalnızca belirli rollerin açabildiği sayfalar. Asıl kontrol backend'dedir; bu yalnızca doğru ekranı göstermek içindir. */
export function RequireRole({ roles }: { roles: readonly string[] }) {
  const { user } = useAuth()
  return hasAnyRole(user, roles) ? <Outlet /> : <ForbiddenPage />
}

/** Giriş sayfası gibi yalnızca oturum açmamış kullanıcılara yönelik sayfalar. */
export function AnonymousOnly() {
  const { status, user } = useAuth()
  const [params] = useSearchParams()

  if (status === 'loading') return <PageLoader fullScreen />
  if (user) {
    return <Navigate to={user.mustChangePassword ? '/sifre-degistir' : (safeRedirectPath(params.get('devam')) ?? homePathFor(user))} replace />
  }
  return <Outlet />
}

export function HomeRedirect() {
  const { user } = useAuth()
  return <Navigate to={user ? homePathFor(user) : '/giris'} replace />
}
