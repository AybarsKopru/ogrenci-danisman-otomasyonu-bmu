import { expect, test } from '@playwright/test'
import { login } from '../support/auth'
import { ADMIN_EMAIL, ADMIN_INITIAL_PASSWORD, ADMIN_PASSWORD } from '../support/env'

/**
 * İlk kurulum: .env'den oluşan ilk Admin hesabı ilk girişte şifresini değiştirmek zorundadır.
 * Diğer testler Admin olarak yeni şifreyle girer. Test sistemi yeniden kurulmadan ikinci kez çalıştırılırsa
 * şifre zaten değişmiş olduğundan bu adım atlanır.
 */
test('ilk Admin girişte şifresini değiştirmeden başka sayfaya geçemez', async ({ page, request }) => {
  const probe = await request.post('/api/v1/auth/login', { data: { email: ADMIN_EMAIL, password: ADMIN_INITIAL_PASSWORD } })
  test.skip(probe.status() !== 200, 'Admin şifresi daha önce değiştirilmiş (test sistemi yeniden kurulmadı).')

  await login(page, { email: ADMIN_EMAIL, password: ADMIN_INITIAL_PASSWORD })
  await expect(page).toHaveURL(/\/sifre-degistir$/)
  await expect(page.getByText('ilk girişte size verilen şifreyi değiştirmeniz gerekiyor')).toBeVisible()

  // Adres çubuğuna başka sayfa yazmak işe yaramaz
  await page.goto('/panel')
  await expect(page).toHaveURL(/\/sifre-degistir$/)

  await page.locator('input[name="currentPassword"]').fill(ADMIN_INITIAL_PASSWORD)
  await page.locator('input[name="newPassword"]').fill(ADMIN_PASSWORD)
  await page.locator('input[name="confirmPassword"]').fill(ADMIN_PASSWORD)
  await page.getByRole('button', { name: 'Şifreyi değiştir' }).click()

  await expect(page).toHaveURL(/\/panel$/)
  await expect(page.getByText('Şifreniz değiştirildi')).toBeVisible()

  // Eski şifre artık geçersiz
  const old = await request.post('/api/v1/auth/login', { data: { email: ADMIN_EMAIL, password: ADMIN_INITIAL_PASSWORD } })
  expect(old.status()).toBe(401)
})
