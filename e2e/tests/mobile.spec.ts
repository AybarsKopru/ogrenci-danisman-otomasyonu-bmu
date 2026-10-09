import { expect, test, type Page } from '@playwright/test'
import { login } from '../support/auth'
import { accounts } from '../support/env'

/** Telefon ekranında (Pixel 7) sayfalar yatay kaydırma gerektirmemeli ve menü açılabilmeli. */
async function expectNoHorizontalScroll(page: Page, label: string) {
  await page.waitForLoadState('networkidle')
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)
  expect(overflow, `${label}: sayfa ekrandan ${overflow}px taşıyor`).toBeLessThanOrEqual(0)
}

test.describe('Mobil görünüm', () => {
  test('giriş ve kayıt sayfaları telefona sığar', async ({ page }) => {
    for (const path of ['/giris', '/kayit', '/kvkk']) {
      await page.goto(path)
      await expectNoHorizontalScroll(page, path)
    }
  })

  test('menü düğmeyle açılır ve sayfalar arasında gezilir', async ({ page }) => {
    await login(page, accounts.official)
    const nav = page.getByRole('navigation', { name: 'Ana menü' })
    await expect(nav).toBeHidden()
    await page.getByRole('button', { name: 'Menüyü aç' }).click()
    await nav.getByRole('link', { name: 'Danışmanlar' }).click()
    await expect(page).toHaveURL(/\/danismanlar$/)
    await expect(nav).toBeHidden()
  })

  test('personel ekranları telefona sığar', async ({ page }) => {
    await login(page, accounts.admin)
    for (const path of ['/panel', '/ogrenciler', '/danismanlar', '/aktarimlar', '/kullanicilar', '/fakulteler', '/loglar']) {
      await page.goto(path)
      await expectNoHorizontalScroll(page, path)
    }
  })

  test('danışman öğrenci listesini ve detayını telefonda görür', async ({ page }) => {
    await login(page, accounts.advisor1)
    await expectNoHorizontalScroll(page, '/ogrenciler')
    await page.getByText(accounts.student1.name).first().click()
    await expect(page).toHaveURL(/\/ogrenciler\/[0-9a-f-]+$/)
    await expectNoHorizontalScroll(page, 'öğrenci detayı')
  })

  test('öğrenci kendi bilgilerini telefonda görür', async ({ page }) => {
    await login(page, accounts.student1)
    await expect(page).toHaveURL(/\/bilgilerim$/)
    await expectNoHorizontalScroll(page, '/bilgilerim')
  })
})
