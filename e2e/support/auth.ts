import { expect, type APIRequestContext, type Browser, type Page } from '@playwright/test'
import { BASE_URL, type Account } from './env'

/**
 * Ayrı bir tarayıcı oturumu (context) açıp verilen hesapla giriş yapar. Aynı testte birden çok rol
 * (ör. Öğrenci İşleri ve danışman) yan yana denenirken oturumlar birbirine karışmasın diye kullanılır.
 */
export async function pageAs(browser: Browser, account: Account): Promise<Page> {
  const context = await browser.newContext({ baseURL: BASE_URL, locale: 'tr-TR', timezoneId: 'Europe/Istanbul' })
  const page = await context.newPage()
  await login(page, account)
  return page
}

/** Arayüzden giriş yapar ve giriş sayfasından çıkılmasını bekler. */
export async function login(page: Page, account: Account) {
  await page.goto('/giris')
  await page.getByLabel('E-posta').fill(account.email)
  await page.locator('input[autocomplete="current-password"]').fill(account.password)
  await page.getByRole('button', { name: 'Giriş yap' }).click()
  await expect(page).not.toHaveURL(/\/giris/)
}

/** Hesap menüsünden çıkış yapar. */
export async function logout(page: Page) {
  await page.getByRole('button', { name: 'Hesap menüsü' }).click()
  await page.getByRole('menuitem', { name: 'Çıkış yap' }).click()
  await expect(page).toHaveURL(/\/giris$/)
}

/** API üzerinden giriş yapıp access token döner (yetki sınırlarını doğrudan API'de denemek için). */
export async function apiToken(request: APIRequestContext, account: Account): Promise<string> {
  const response = await request.post('/api/v1/auth/login', { data: { email: account.email, password: account.password } })
  expect(response.status(), `${account.email} API girişi`).toBe(200)
  return ((await response.json()) as { accessToken: string }).accessToken
}

export const bearer = (token: string) => ({ Authorization: `Bearer ${token}` })

/** Öğrenci numarasından öğrencinin kimliğini (id) bulur (Öğrenci İşleri yetkisiyle). */
export async function studentIdByNumber(request: APIRequestContext, staffToken: string, studentNumber: string): Promise<string> {
  const response = await request.get(`/api/v1/students?search=${encodeURIComponent(studentNumber)}`, { headers: bearer(staffToken) })
  expect(response.status()).toBe(200)
  const page = (await response.json()) as { items: { id: string; studentNumber: string }[] }
  const student = page.items.find((item) => item.studentNumber === studentNumber)
  expect(student, `${studentNumber} numaralı öğrenci`).toBeTruthy()
  return student!.id
}
