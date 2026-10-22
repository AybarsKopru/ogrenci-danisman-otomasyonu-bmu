import { expect, test } from '@playwright/test'
import { createStudent } from '../support/api'
import { apiToken, bearer, pageAs } from '../support/auth'
import { accounts } from '../support/env'

/**
 * Silme uçtan uca: Admin öğrenciyi gerekçesiyle çöp kutusuna taşır → öğrenci listelerden kalkar ve API'den 404 döner →
 * çöp kutusunda ve log kayıtlarında (kim, hangi kayıt, gerekçe) görünür → geri alınınca kayıt geri gelir.
 */
test('öğrenci silme → çöp kutusu ve log → geri alma', async ({ browser, request }) => {
  const token = await apiToken(request, accounts.admin)
  const student = await createStudent(request, token, 'Silinecek')
  const name = `${student.personal.firstName} ${student.personal.lastName}`
  const reason = 'Uçtan uca test: mükerrer kayıt'
  const admin = await pageAs(browser, accounts.admin)

  await test.step('Admin öğrenciyi gerekçesiyle siler', async () => {
    await admin.goto(`/ogrenciler/${student.id}`)
    await admin.getByRole('button', { name: 'Sil' }).click()
    const dialog = admin.getByRole('dialog')
    await dialog.getByLabel(/Silme gerekçesi/).fill(reason)
    await dialog.getByRole('button', { name: 'Çöp kutusuna taşı' }).click()
    await expect(admin).toHaveURL(/\/ogrenciler$/)
    await expect(admin.getByText(`${name} çöp kutusuna taşındı`)).toBeVisible()

    const detail = await request.get(`/api/v1/students/${student.id}`, { headers: bearer(token) })
    expect(detail.status()).toBe(404)
  })

  await test.step('çöp kutusunda ve log kayıtlarında görünür', async () => {
    await admin.goto('/cop-kutusu')
    const row = admin.getByRole('row', { name: new RegExp(name) })
    await expect(row).toContainText(reason)

    await admin.goto(`/loglar?subjectStudentId=${student.id}&action=MovedToTrash`)
    const log = admin.getByRole('table', { name: 'Log kayıtları' }).getByRole('row', { name: /Çöp kutusuna taşındı/ })
    await expect(log).toContainText(name)
    await expect(log).toContainText(`Gerekçe: ${reason}`)
  })

  await test.step('geri alınınca kayıt geri gelir', async () => {
    await admin.goto('/cop-kutusu')
    await admin.getByRole('button', { name: `${name} geri al` }).click()
    await admin.getByRole('dialog').getByRole('button', { name: 'Geri al' }).click()
    await expect(admin.getByText(`${name} geri alındı`)).toBeVisible()

    await admin.goto(`/ogrenciler/${student.id}`)
    await expect(admin.getByRole('heading', { name })).toBeVisible()
  })
})
