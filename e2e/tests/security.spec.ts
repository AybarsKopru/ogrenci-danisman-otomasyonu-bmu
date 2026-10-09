import { expect, test } from '@playwright/test'
import { assignAdvisor, createStudent } from '../support/api'
import { apiToken, login } from '../support/auth'
import { accounts } from '../support/env'

test.describe('Güvenlik', () => {
  test('uygulama sayfaları güvenlik başlıklarıyla gelir', async ({ request }) => {
    const response = await request.get('/giris')
    expect(response.status()).toBe(200)
    const headers = response.headers()
    expect(headers['content-security-policy']).toContain("script-src 'self'")
    expect(headers['content-security-policy']).toContain("frame-ancestors 'none'")
    expect(headers['x-frame-options']).toBe('DENY')
    expect(headers['x-content-type-options']).toBe('nosniff')
    expect(headers['referrer-policy']).toBeTruthy()
    expect(headers['permissions-policy']).toContain('camera=()')
    expect(headers['cross-origin-opener-policy']).toBe('same-origin')
    expect(headers['cross-origin-embedder-policy']).toBe('require-corp')
    expect(headers['cross-origin-resource-policy']).toBe('same-origin')
    expect(headers['x-robots-tag']).toContain('noindex')
    // Sunucu yazılımının sürümü söylenmez
    expect(headers['server'] ?? '').not.toMatch(/\d/)
  })

  test('arama motorlarına dizine eklememesi söylenir', async ({ request }) => {
    const robots = await request.get('/robots.txt')
    expect(robots.status()).toBe(200)
    expect(await robots.text()).toContain('Disallow: /')
  })

  test('API yanıtları önbelleğe alınmaz ve sıkı başlıklarla gelir', async ({ request }) => {
    const token = await apiToken(request, accounts.official)
    const response = await request.get('/api/v1/students', { headers: { Authorization: `Bearer ${token}` } })
    expect(response.status()).toBe(200)
    const headers = response.headers()
    expect(headers['cache-control']).toContain('no-store')
    expect(headers['content-security-policy']).toContain("default-src 'none'")
    expect(headers['x-content-type-options']).toBe('nosniff')
    expect(headers['server'] ?? '').not.toMatch(/kestrel|\d/i)
    expect(headers['x-powered-by']).toBeUndefined()
  })

  test('hatalar iç ayrıntı (stack trace) içermeyen standart biçimde döner', async ({ request }) => {
    const response = await request.post('/api/v1/auth/login', { data: '{bozuk json', headers: { 'Content-Type': 'application/json' } })
    expect(response.status()).toBe(400)
    const body = await response.text()
    expect(body).toContain('traceId')
    expect(body).not.toMatch(/at StudentAdvisory|Exception|\.cs:line/)
  })

  test('refresh token yalnızca HttpOnly + Secure + SameSite=Strict cookie olarak tutulur, access token tarayıcı depolamasına yazılmaz', async ({
    page,
    context,
  }) => {
    const loginResponse = page.waitForResponse((r) => r.url().endsWith('/api/v1/auth/login') && r.status() === 200)
    await login(page, accounts.official)
    const { accessToken } = (await (await loginResponse).json()) as { accessToken: string }

    const cookie = (await context.cookies()).find((c) => c.name === 'refresh_token')
    expect(cookie, 'refresh_token cookie').toBeTruthy()
    expect(cookie!.httpOnly).toBe(true)
    expect(cookie!.secure).toBe(true)
    expect(cookie!.sameSite).toBe('Strict')
    expect(cookie!.path).toBe('/api/v1/auth')

    const stored = await page.evaluate(() => ({
      cookies: document.cookie,
      local: JSON.stringify({ ...localStorage }),
      session: JSON.stringify({ ...sessionStorage }),
    }))
    expect(stored.cookies).not.toContain('refresh_token')
    expect(stored.local).not.toContain(accessToken)
    expect(stored.session).not.toContain(accessToken)
    expect(stored.local).not.toContain('Bearer')
  })

  test('öğrenci listesindeki arama metni (TC olabilir) adres çubuğuna yazılmaz', async ({ page }) => {
    await login(page, accounts.official)
    await page.getByLabel('Ara').fill('10000000146')
    await page.waitForTimeout(800)
    expect(page.url()).not.toContain('10000000146')
  })

  test('not içeriğindeki HTML/script çalıştırılmaz, düz metin gösterilir (XSS)', async ({ page, request }) => {
    const official = await apiToken(request, accounts.official)
    const student = await createStudent(request, official, 'Xss')
    await assignAdvisor(request, official, student.id, accounts.advisor1.email)

    const payload = `<img src=x onerror="window.__xss=1"><script>window.__xss=2</script>`
    const browserDialogs: string[] = []
    page.on('dialog', (dialog) => {
      browserDialogs.push(dialog.message())
      void dialog.dismiss()
    })

    await login(page, accounts.advisor1)
    await page.goto(`/ogrenciler/${student.id}?sekme=notlar`)
    await page.getByRole('button', { name: 'Yeni not' }).click()
    const dialog = page.getByRole('dialog', { name: 'Yeni not' })
    await dialog.locator('input[name="subject"]').fill('<b>kalın konu</b>')
    await dialog.locator('textarea[name="content"]').fill(payload)
    await dialog.getByRole('button', { name: 'Kaydet' }).click()
    await expect(page.getByText('Not eklendi.')).toBeVisible()

    await expect(page.getByText(payload)).toBeVisible()
    await expect(page.getByText('<b>kalın konu</b>')).toBeVisible()
    expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined()
    await expect(page.locator('main img[src="x"]')).toHaveCount(0)
    expect(browserDialogs).toEqual([])
  })
})
