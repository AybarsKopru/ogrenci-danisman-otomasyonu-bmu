import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { AppProviders } from '../app/AppProviders'
import { createQueryClient } from '../app/queryClient'
import { routes } from '../app/routes'
import type { UserInfo } from '../api/types.gen'
import { json, mockApi, problem, type Handlers } from './mockApi'

export const testUsers = {
  admin: { id: '00000000-0000-0000-0000-000000000001', email: 'admin@test.local', fullName: 'Ada Yönetici', roles: ['Admin'], mustChangePassword: false },
  official: { id: '00000000-0000-0000-0000-000000000002', email: 'yetkili@test.local', fullName: 'Okan Yetkili', roles: ['SchoolOfficial'], mustChangePassword: false },
  advisor: { id: '00000000-0000-0000-0000-000000000003', email: 'danisman@test.local', fullName: 'Ayşe Yılmaz', roles: ['Advisor'], mustChangePassword: false },
  student: { id: '00000000-0000-0000-0000-000000000004', email: 'ogrenci@test.local', fullName: 'Can Öğrenci', roles: ['Student'], mustChangePassword: false },
} satisfies Record<string, UserInfo>

export const authResponse = (user: UserInfo) => ({
  accessToken: `token-${user.id}`,
  accessTokenExpiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
  user,
})

/**
 * Uygulamayı gerçek sayfa yolları ve sağlayıcılarla, verilen adreste çizer. user verilirse oturum açık başlar
 * (sayfa açılışındaki oturum yenileme isteği bu kullanıcıyı döner), verilmezse oturum kapalıdır.
 */
export function renderApp(path: string, { user, handlers = {} }: { user?: UserInfo; handlers?: Handlers } = {}) {
  const api = mockApi({
    'POST /api/v1/auth/refresh': () => (user ? json(200, authResponse(user)) : problem(401, 'auth.session_expired', 'Oturumunuz sona erdi.')),
    'GET /api/v1/faculties': json(200, []),
    ...handlers,
  })
  const router = createMemoryRouter(routes, { initialEntries: [path] })
  const queryClient = createQueryClient()
  queryClient.setDefaultOptions({ queries: { retry: false, staleTime: 0 } })

  render(
    <AppProviders queryClient={queryClient}>
      <RouterProvider router={router} />
    </AppProviders>,
  )
  return { api, router, queryClient, userEvent: userEvent.setup() }
}
