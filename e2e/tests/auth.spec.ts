import { expect, test } from '@playwright/test'
import { login, logout } from '../support/auth'
import { accounts } from '../support/env'

test.describe('Giriş ve oturum', () => {
  const homes = [
    { role: 'Admin', account: accounts.admin, home: /\/panel$/, menu: 'Log kayıtları' },
    { role: 'Okul Yetkilisi', account: accounts.official, home: /\/ogrenciler$/, menu: 'Okul sisteminden aktarım' },
    { role: 'Danışman', account: accounts.advisor1, home: /\/ogrenciler$/, menu: 'Profilim' },
    { role: 'Öğrenci', account: accounts.student1, home: /\/bilgilerim$/, menu: 'Bilgilerim' },
  ]

  for (const { role, account, home, menu } of homes) {
    test(`${role} girişte kendi ana sayfasını ve menüsünü görür, çıkış yapabilir`, async ({ page }) => {
      await login(page, account)
      await expect(page).toHaveURL(home)
      await expect(page.getByRole('navigation', { name: 'Ana menü' }).getByRole('link', { name: menu })).toBeVisible()
      await logout(page)
      // Çıkıştan sonra korumalı sayfa açılmaz
      await page.goto('/ogrenciler')
      await expect(page).toHaveURL(/\/giris/)
    })
  }

  test('yanlış şifrede hata gösterilir ve giriş yapılmaz', async ({ page }) => {
    await page.goto('/giris')
    await page.getByLabel('E-posta').fill(accounts.official.email)
    await page.locator('input[autocomplete="current-password"]').fill('Yanlis-Sifre-12345')
    await page.getByRole('button', { name: 'Giriş yap' }).click()
    await expect(page.getByRole('alert')).toContainText(/hatalı/i)
    await expect(page).toHaveURL(/\/giris/)
  })

  test('menüde olmayan rolün menü öğeleri gösterilmez', async ({ page }) => {
    await login(page, accounts.advisor1)
    const nav = page.getByRole('navigation', { name: 'Ana menü' })
    await expect(nav.getByRole('link', { name: 'Öğrencilerim' })).toBeVisible()
    for (const hidden of ['Panel', 'Kullanıcılar', 'Log kayıtları', 'Danışmanlar', 'Okul sisteminden aktarım']) {
      await expect(nav.getByRole('link', { name: hidden, exact: true })).toHaveCount(0)
    }
  })

  test('giriş gerektiren sayfa, girişten sonra kaldığı yere döner', async ({ page }) => {
    await page.goto('/profilim')
    await expect(page).toHaveURL(/\/giris\?devam=%2Fprofilim$/)
    await page.getByLabel('E-posta').fill(accounts.advisor1.email)
    await page.locator('input[autocomplete="current-password"]').fill(accounts.advisor1.password)
    await page.getByRole('button', { name: 'Giriş yap' }).click()
    await expect(page).toHaveURL(/\/profilim$/)
  })

  test('dönüş adresi başka bir siteye yönlendiremez (açık yönlendirme yok)', async ({ page }) => {
    await page.goto('/giris?devam=%2F%2Fkotu-site.example%2Fgiris')
    await page.getByLabel('E-posta').fill(accounts.official.email)
    await page.locator('input[autocomplete="current-password"]').fill(accounts.official.password)
    await page.getByRole('button', { name: 'Giriş yap' }).click()
    await expect(page).toHaveURL(/127\.0\.0\.1:\d+\/ogrenciler$/)
  })

  test('sayfa yenilenince oturum açık kalır (refresh cookie ile geri yüklenir)', async ({ page }) => {
    await login(page, accounts.official)
    await page.reload()
    await expect(page).toHaveURL(/\/ogrenciler$/)
    await expect(page.getByRole('button', { name: 'Hesap menüsü' })).toBeVisible()
  })

  test('bir sekmede çıkış yapılınca diğer sekme de çıkış yapar', async ({ page, context }) => {
    await login(page, accounts.official)
    const second = await context.newPage()
    await second.goto('/danismanlar')
    await expect(second.getByRole('button', { name: 'Hesap menüsü' })).toBeVisible()

    await logout(page)
    await expect(second).toHaveURL(/\/giris/)
  })
})
