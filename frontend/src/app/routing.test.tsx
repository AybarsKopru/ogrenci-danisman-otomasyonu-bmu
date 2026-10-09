import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json } from '../test/mockApi'
import { studentPage } from '../test/fixtures'
import { renderApp, testUsers } from '../test/renderApp'

describe('sayfa erişimi ve rol bazlı menü', () => {
  it('giriş yapmamış kullanıcıyı giriş sayfasına, dönüş adresiyle yönlendirir', async () => {
    const { router } = renderApp('/ogrenciler?classYear=2')

    expect(await screen.findByRole('heading', { name: 'Giriş yap' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/giris')
    expect(router.state.location.search).toBe(`?devam=${encodeURIComponent('/ogrenciler?classYear=2')}`)
  })

  it('danışmana yalnızca kendi menüsünü gösterir', async () => {
    renderApp('/ogrenciler', { user: testUsers.advisor, handlers: { 'GET /api/v1/students': json(200, studentPage([])) } })

    const menu = await screen.findByRole('navigation', { name: 'Ana menü' })
    expect(within(menu).getByRole('link', { name: 'Öğrencilerim' })).toBeInTheDocument()
    expect(within(menu).getByRole('link', { name: 'Profilim' })).toBeInTheDocument()
    expect(within(menu).queryByRole('link', { name: 'Kullanıcılar' })).not.toBeInTheDocument()
    expect(within(menu).queryByRole('link', { name: 'Panel' })).not.toBeInTheDocument()
    expect(within(menu).queryByRole('link', { name: 'Danışmanlar' })).not.toBeInTheDocument()
  })

  it('yetkisi olmayan sayfayı adres çubuğundan açan kullanıcıya "yetkiniz yok" gösterir', async () => {
    renderApp('/kullanicilar', { user: testUsers.advisor })

    expect(await screen.findByText('Bu sayfayı görüntüleme yetkiniz yok')).toBeInTheDocument()
  })

  it('öğrenci, öğrenci listesini açamaz', async () => {
    renderApp('/ogrenciler', { user: testUsers.student })

    expect(await screen.findByText('Bu sayfayı görüntüleme yetkiniz yok')).toBeInTheDocument()
  })

  it('ilk girişte şifresini değiştirmesi gereken kullanıcıyı şifre değiştirme sayfasına yönlendirir', async () => {
    const { router } = renderApp('/panel', { user: { ...testUsers.admin, mustChangePassword: true } })

    expect(await screen.findByText(/ilk girişte size verilen şifreyi değiştirmeniz gerekiyor/)).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/sifre-degistir')
  })

  it('çıkış yapınca giriş sayfası önceki kullanıcının sayfasını dönüş adresi olarak tutmaz', async () => {
    const { userEvent, router, api } = renderApp('/ogrenciler?classYear=3', {
      user: testUsers.official,
      handlers: { 'GET /api/v1/students': json(200, studentPage([])), 'POST /api/v1/auth/logout': new Response(null, { status: 204 }) },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Hesap menüsü' }))
    await userEvent.click(await screen.findByRole('menuitem', { name: 'Çıkış yap' }))

    expect(await screen.findByRole('heading', { name: 'Giriş yap' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/giris')
    expect(router.state.location.search).toBe('')
    expect(api.callsTo('POST', '/api/v1/auth/logout')).toHaveLength(1)
  })

  it('ana sayfa, role göre doğru sayfayı açar', async () => {
    const { router } = renderApp('/', { user: testUsers.official, handlers: { 'GET /api/v1/students': json(200, studentPage([])) } })

    expect(await screen.findByRole('heading', { name: 'Öğrenciler' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/ogrenciler')
  })
})
