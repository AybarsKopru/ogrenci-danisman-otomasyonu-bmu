import { act, fireEvent, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { json, noContent } from '../test/mockApi'
import { studentPage } from '../test/fixtures'
import { renderApp, testUsers } from '../test/renderApp'

const MINUTE = 60_000

async function openApp() {
  // Sahte saat uygulama açılmadan kurulur (zamanlayıcılar sahte saate bağlansın); gerçek zamanla da ilerler
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const app = renderApp('/ogrenciler', {
    user: testUsers.official,
    handlers: { 'GET /api/v1/students': json(200, studentPage([])), 'POST /api/v1/auth/logout': noContent() },
  })
  await screen.findByRole('heading', { name: 'Öğrenciler' })
  return app
}

const advance = (ms: number) => act(async () => void (await vi.advanceTimersByTimeAsync(ms)))

describe('hareketsizlikte otomatik çıkış', () => {
  afterEach(() => vi.useRealTimers())

  it('29 dakika işlem yapılmazsa uyarı gösterir, 30. dakikada oturumu kapatır', async () => {
    const { api, router } = await openApp()

    await advance(29 * MINUTE + 5_000)
    expect(screen.getByText('Oturumunuz kapanmak üzere')).toBeInTheDocument()

    await advance(MINUTE)
    vi.useRealTimers()

    expect(await screen.findByText(/Uzun süre işlem yapmadığınız için/)).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/giris')
    expect(api.callsTo('POST', '/api/v1/auth/logout')).toHaveLength(1)
  })

  it('"Oturumu açık tut" denince süre yeniden başlar', async () => {
    const { api } = await openApp()

    await advance(29 * MINUTE + 5_000)
    fireEvent.click(screen.getByRole('button', { name: 'Oturumu açık tut' }))
    await advance(10 * MINUTE)

    expect(screen.queryByText('Oturumunuz kapanmak üzere')).not.toBeInTheDocument()
    expect(api.callsTo('POST', '/api/v1/auth/logout')).toHaveLength(0)
  })

  it('kullanıcı işlem yaptıkça oturum kapanmaz', async () => {
    const { api } = await openApp()

    for (let i = 0; i < 4; i++) {
      await advance(20 * MINUTE)
      fireEvent.keyDown(window, { key: 'a' })
    }

    expect(screen.queryByText('Oturumunuz kapanmak üzere')).not.toBeInTheDocument()
    expect(api.callsTo('POST', '/api/v1/auth/logout')).toHaveLength(0)
  })
})
