import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { assignAdvisor, createStudent } from '../support/api'
import { apiToken, login } from '../support/auth'
import { accounts, type Account } from '../support/env'

/**
 * Erişilebilirlik taraması (axe-core): WCAG 2.1 A ve AA kurallarına aykırı bir şey bulunursa test kırmızı olur.
 * Kontrast, form etiketleri, başlık sırası, klavye ile erişim, ARIA kullanımı gibi kurallar denetlenir.
 */
async function scan(page: Page, label: string) {
  // Sayfa tamamen yüklenip yükleniyor göstergeleri kaybolduktan sonra taranır
  await page.waitForLoadState('networkidle')
  await expect(page.getByRole('progressbar')).toHaveCount(0)
  // Açılış animasyonu sürerken (yarı saydam pencere) kontrast yanlış ölçülür
  await page.waitForFunction(() => document.getAnimations().every((animation) => animation.playState !== 'running'))
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze()
  const summary = results.violations.map(
    (violation) => `${violation.id} (${violation.impact}): ${violation.help}\n    ${violation.nodes.map((node) => node.target.join(' ')).join('\n    ')}`,
  )
  expect(summary, `${label} sayfasındaki erişilebilirlik sorunları`).toEqual([])
}

test.describe('Erişilebilirlik (WCAG 2.1 AA)', () => {
  for (const path of ['/giris', '/kayit', '/sifre-unuttum', '/kvkk']) {
    test(`herkese açık sayfa: ${path}`, async ({ page }) => {
      await page.goto(path)
      await scan(page, path)
    })
  }

  const rolePages: { role: string; account: Account; paths: string[] }[] = [
    { role: 'Admin', account: accounts.admin, paths: ['/panel', '/kullanicilar', '/fakulteler', '/loglar', '/cop-kutusu'] },
    { role: 'Okul Yetkilisi', account: accounts.official, paths: ['/ogrenciler', '/danismanlar', '/aktarimlar', '/ogrenciler/yeni'] },
    { role: 'Danışman', account: accounts.advisor1, paths: ['/ogrenciler', '/profilim'] },
    { role: 'Öğrenci', account: accounts.student1, paths: ['/bilgilerim'] },
  ]
  for (const { role, account, paths } of rolePages) {
    test(`${role} sayfaları`, async ({ page }) => {
      await login(page, account)
      for (const path of paths) {
        await page.goto(path)
        await scan(page, path)
      }
    })
  }

  test('öğrenci detayı ve not ekranı', async ({ page, request }) => {
    const official = await apiToken(request, accounts.official)
    const student = await createStudent(request, official, 'Erisim')
    await assignAdvisor(request, official, student.id, accounts.advisor1.email)

    await login(page, accounts.advisor1)
    await page.goto(`/ogrenciler/${student.id}`)
    await scan(page, 'öğrenci detayı')
    await page.goto(`/ogrenciler/${student.id}?sekme=notlar`)
    await scan(page, 'notlar')
    await page.getByRole('button', { name: 'Yeni not' }).click()
    await expect(page.getByRole('dialog', { name: 'Yeni not' })).toBeVisible()
    await scan(page, 'yeni not penceresi')
  })
})
