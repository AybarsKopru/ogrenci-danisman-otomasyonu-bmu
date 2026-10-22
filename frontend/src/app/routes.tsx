import type { ComponentType } from 'react'
import type { RouteObject } from 'react-router'
import { AnonymousOnly, HomeRedirect, RequireAuth, RequireRole } from '../auth/guards'
import { STAFF_ROLES, STUDENT_VIEWER_ROLES } from '../auth/roles'
import { PageLoader } from '../components/PageLoader'
import { NotFoundPage } from '../components/StatePages'
import { Roles } from '../lib/labels'
import { AppLayout } from './AppLayout'
import { Root } from './Root'
import { RouteErrorPage } from './RouteErrorPage'

/** Sayfalar ilk açıldıklarında yüklenir (uygulamanın ilk açılışı hızlı olsun). */
const page = (load: () => Promise<{ default: ComponentType }>) => ({
  lazy: async () => ({ Component: (await load()).default }),
})

/**
 * Sayfa yolları. E-postalardaki bağlantılar (doğrulama, şifre sıfırlama, davet, giriş) bu yollarla uyumludur:
 * /eposta-dogrula, /sifre-sifirla, /davet, /giris
 */
export const routes: RouteObject[] = [
  {
    element: <Root />,
    errorElement: <RouteErrorPage />,
    hydrateFallbackElement: <PageLoader fullScreen />,
    children: [
      {
        element: <AnonymousOnly />,
        children: [
          { path: 'giris', ...page(() => import('../features/auth/LoginPage')) },
          { path: 'kayit', ...page(() => import('../features/registration/RegisterPage')) },
          { path: 'sifre-unuttum', ...page(() => import('../features/auth/ForgotPasswordPage')) },
        ],
      },
      { path: 'sifre-sifirla', ...page(() => import('../features/auth/ResetPasswordPage')) },
      { path: 'eposta-dogrula', ...page(() => import('../features/auth/ConfirmEmailPage')) },
      { path: 'davet', ...page(() => import('../features/auth/AcceptInvitationPage')) },
      { path: 'kvkk', ...page(() => import('../features/registration/PrivacyNoticePage')) },
      {
        element: <RequireAuth />,
        children: [
          { path: 'sifre-degistir', ...page(() => import('../features/auth/ChangePasswordPage')) },
          {
            element: <AppLayout />,
            errorElement: <RouteErrorPage />,
            children: [
              { index: true, element: <HomeRedirect /> },
              {
                element: <RequireRole roles={[Roles.Student]} />,
                children: [{ path: 'bilgilerim', ...page(() => import('../features/me/MyStudentPage')) }],
              },
              {
                element: <RequireRole roles={[Roles.Advisor]} />,
                children: [{ path: 'profilim', ...page(() => import('../features/me/MyAdvisorProfilePage')) }],
              },
              {
                element: <RequireRole roles={STUDENT_VIEWER_ROLES} />,
                children: [
                  { path: 'ogrenciler', ...page(() => import('../features/students/StudentListPage')) },
                  { path: 'ogrenciler/:studentId', ...page(() => import('../features/students/StudentDetailPage')) },
                ],
              },
              {
                element: <RequireRole roles={STAFF_ROLES} />,
                children: [
                  { path: 'ogrenciler/yeni', ...page(() => import('../features/students/StudentCreatePage')) },
                  { path: 'ogrenciler/:studentId/duzenle', ...page(() => import('../features/students/StudentEditPage')) },
                  { path: 'danismanlar', ...page(() => import('../features/advisors/AdvisorListPage')) },
                  { path: 'aktarimlar', ...page(() => import('../features/imports/ImportListPage')) },
                  { path: 'aktarimlar/:importId', ...page(() => import('../features/imports/ImportDetailPage')) },
                ],
              },
              {
                element: <RequireRole roles={[Roles.Admin]} />,
                children: [
                  { path: 'panel', ...page(() => import('../features/admin/DashboardPage')) },
                  { path: 'loglar', ...page(() => import('../features/admin/AuditLogPage')) },
                  { path: 'cop-kutusu', ...page(() => import('../features/trash/TrashPage')) },
                  { path: 'kullanicilar', ...page(() => import('../features/users/UsersPage')) },
                  { path: 'fakulteler', ...page(() => import('../features/organization/OrganizationPage')) },
                ],
              },
              { path: '*', element: <NotFoundPage /> },
            ],
          },
        ],
      },
    ],
  },
]
