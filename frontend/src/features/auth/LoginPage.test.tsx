import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, noContent, problem } from '../../test/mockApi'
import { studentDetail, studentPage } from '../../test/fixtures'
import { authResponse, renderApp, testUsers } from '../../test/renderApp'

describe('giriş sayfası', () => {
  it('başarılı girişten sonra role göre ana sayfayı açar', async () => {
    const { userEvent, router, api } = renderApp('/giris', {
      handlers: {
        'POST /api/v1/auth/login': json(200, authResponse(testUsers.student)),
        'GET /api/v1/me/student': json(200, studentDetail()),
        'GET /api/v1/me/student/advisor': problem(404, 'student.no_advisor', 'Henüz bir danışman atanmadı.'),
      },
    })

    await userEvent.type(await screen.findByLabelText(/E-posta/), 'ogrenci@test.local')
    await userEvent.type(screen.getByLabelText(/^Şifre/, { selector: 'input' }), 'Gecerli-Sifre-123')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByRole('heading', { name: 'Bilgilerim' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/bilgilerim')
    expect(api.callsTo('POST', '/api/v1/auth/login')[0].body).toEqual({ email: 'ogrenci@test.local', password: 'Gecerli-Sifre-123' })
  })

  it('girişten sonra kullanıcının açmak istediği sayfaya döner', async () => {
    const { userEvent, router } = renderApp('/giris?devam=%2Fogrenciler%3FclassYear%3D2', {
      handlers: {
        'POST /api/v1/auth/login': json(200, authResponse(testUsers.official)),
        'GET /api/v1/students': json(200, studentPage([])),
      },
    })

    await userEvent.type(await screen.findByLabelText(/E-posta/), 'yetkili@test.local')
    await userEvent.type(screen.getByLabelText(/^Şifre/, { selector: 'input' }), 'Gecerli-Sifre-123')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByRole('heading', { name: 'Öğrenciler' })).toBeInTheDocument()
    expect(router.state.location.pathname + router.state.location.search).toBe('/ogrenciler?classYear=2')
  })

  it('başka siteye yönlendiren dönüş adresini kabul etmez', async () => {
    const { userEvent, router } = renderApp('/giris?devam=%2F%2Fkotu.site', {
      handlers: {
        'POST /api/v1/auth/login': json(200, authResponse(testUsers.official)),
        'GET /api/v1/students': json(200, studentPage([])),
      },
    })

    await userEvent.type(await screen.findByLabelText(/E-posta/), 'yetkili@test.local')
    await userEvent.type(screen.getByLabelText(/^Şifre/, { selector: 'input' }), 'Gecerli-Sifre-123')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    await screen.findByRole('heading', { name: 'Öğrenciler' })
    expect(router.state.location.pathname).toBe('/ogrenciler')
  })

  it('hatalı şifrede sunucunun mesajını gösterir', async () => {
    const { userEvent } = renderApp('/giris', {
      handlers: { 'POST /api/v1/auth/login': problem(401, 'auth.invalid_credentials', 'E-posta veya şifre hatalı.') },
    })

    await userEvent.type(await screen.findByLabelText(/E-posta/), 'ogrenci@test.local')
    await userEvent.type(screen.getByLabelText(/^Şifre/, { selector: 'input' }), 'Yanlis-Sifre-1')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByText('E-posta veya şifre hatalı.')).toBeInTheDocument()
  })

  it('e-posta doğrulanmamışsa doğrulama e-postasını yeniden gönderme seçeneği sunar', async () => {
    const { userEvent, api } = renderApp('/giris', {
      handlers: {
        'POST /api/v1/auth/login': problem(403, 'auth.email_not_confirmed', 'E-posta adresiniz henüz doğrulanmadı.'),
        'POST /api/v1/auth/resend-confirmation': noContent(),
      },
    })

    await userEvent.type(await screen.findByLabelText(/E-posta/), 'yeni@test.local')
    await userEvent.type(screen.getByLabelText(/^Şifre/, { selector: 'input' }), 'Gecerli-Sifre-123')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Doğrulama e-postasını yeniden gönder' }))

    expect(await screen.findByText(/Yeni doğrulama bağlantısı gönderildi/)).toBeInTheDocument()
    expect(api.callsTo('POST', '/api/v1/auth/resend-confirmation')[0].body).toEqual({ email: 'yeni@test.local' })
  })

  it('boş form gönderilince alanların altında uyarı gösterir ve istek atmaz', async () => {
    const { userEvent, api } = renderApp('/giris')

    await userEvent.click(await screen.findByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByText('E-posta zorunludur.')).toBeInTheDocument()
    expect(screen.getByText('Şifre zorunludur.')).toBeInTheDocument()
    expect(api.callsTo('POST', '/api/v1/auth/login')).toHaveLength(0)
  })
})
