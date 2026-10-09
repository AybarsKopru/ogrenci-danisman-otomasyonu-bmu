import { expect, test, type Page } from '@playwright/test'
import { apiToken, bearer, pageAs, studentIdByNumber } from '../support/auth'
import { nationalId, studentNumber, uniqueEmail } from '../support/data'
import { accounts } from '../support/env'
import { waitForEmailLink } from '../support/mailpit'

const field = (page: Page, name: string) => page.locator(`[name="${name}"]`)

async function choose(page: Page, label: string, option: string) {
  await page.getByRole('combobox', { name: label }).click()
  await page.getByRole('option', { name: option, exact: true }).click()
}

/**
 * Öğrencinin kendi kaydı uçtan uca: form → e-posta doğrulama (Mailpit'ten gelen bağlantı) → Öğrenci İşleri onayı
 * ve danışman ataması → danışman öğrenciyi TC maskeli görür → onaydan sonra öğrenci kimlik bilgisini değiştiremez.
 */
test('kayıt → e-posta doğrulama → onay → danışman ataması', async ({ page, browser, request }) => {
  const email = uniqueEmail('kayit')
  const password = 'Kayit-Deneme-2026'
  const tc = nationalId()
  const number = studentNumber()

  await test.step('öğrenci kayıt formunu doldurur', async () => {
    await page.goto('/kayit')
    await field(page, 'email').fill(email)
    await field(page, 'password').fill(password)
    await field(page, 'confirmPassword').fill(password)
    await page.getByRole('button', { name: 'Devam' }).click()

    await field(page, 'personal.firstName').fill('Kayıt')
    await field(page, 'personal.lastName').fill('Denemesi')
    await field(page, 'personal.nationalId').fill(tc)
    await field(page, 'personal.birthDate').fill('2006-02-11')
    await field(page, 'personal.birthPlace').fill('İzmir')
    await choose(page, 'Cinsiyet', 'Kadın')
    await field(page, 'personal.nationality').fill('TR')
    await page.getByRole('button', { name: 'Devam' }).click()

    await field(page, 'school.studentNumber').fill(number)
    await field(page, 'school.enrollmentDate').fill('2025-09-15')
    await choose(page, 'Fakülte', 'Mühendislik Fakültesi')
    await choose(page, 'Bölüm', 'Bilgisayar Mühendisliği (BLM)')
    await choose(page, 'Sınıf', '1. sınıf')
    await page.getByRole('button', { name: 'Devam' }).click()

    await field(page, 'contact.phone').fill('0532 111 22 33')
    await field(page, 'contact.address.city').fill('İzmir')
    await choose(page, 'Yakınlık', 'Anne')
    await field(page, 'contact.guardians.0.fullName').fill('Veli Denemesi')
    await field(page, 'contact.guardians.0.phone').fill('0532 444 55 66')
    await page.getByRole('button', { name: 'Devam' }).click()

    // Aydınlatma metni okunmadan/onaylanmadan kayıt gönderilemez
    await page.getByRole('button', { name: 'Kaydı gönder' }).click()
    await expect(page.getByText('aydınlatma metnini okuyup onaylamanız gerekiyor')).toBeVisible()
    await page.getByRole('button', { name: 'Aydınlatma metnini oku' }).click()
    await page.getByRole('button', { name: 'Okudum, onaylıyorum' }).click()
    await page.getByRole('button', { name: 'Kaydı gönder' }).click()
    await expect(page.getByRole('heading', { name: 'Kaydınız alındı' })).toBeVisible()
  })

  await test.step('e-posta doğrulanmadan giriş yapılamaz', async () => {
    await page.goto('/giris')
    await page.getByLabel('E-posta').fill(email)
    await page.locator('input[autocomplete="current-password"]').fill(password)
    await page.getByRole('button', { name: 'Giriş yap' }).click()
    await expect(page.getByRole('button', { name: 'Doğrulama e-postasını yeniden gönder' })).toBeVisible()
  })

  await test.step('e-postadaki bağlantıyla adres doğrulanır', async () => {
    const link = await waitForEmailLink(email, '/eposta-dogrula')
    await page.goto(link)
    await expect(page.getByText('E-posta adresiniz doğrulandı.')).toBeVisible()
  })

  await test.step('öğrenci giriş yapar, kaydının onay beklediğini görür', async () => {
    const student = await pageAs(browser, { email, password })
    await expect(student).toHaveURL(/\/bilgilerim$/)
    await expect(student.getByText('Kaydınız onay bekliyor')).toBeVisible()
    await student.context().close()
  })

  const officialToken = await apiToken(request, accounts.official)
  const studentId = await studentIdByNumber(request, officialToken, number)

  await test.step('Öğrenci İşleri kaydı onaylar ve danışman atar', async () => {
    const official = await pageAs(browser, accounts.official)
    await official.goto(`/ogrenciler/${studentId}`)
    await expect(official.getByText('Onay bekliyor').first()).toBeVisible()
    await official.getByRole('button', { name: 'Onayla' }).click()
    const dialog = official.getByRole('dialog', { name: 'Kaydı onayla' })
    await dialog.getByRole('combobox', { name: 'Danışman (isteğe bağlı)' }).fill('Yılmaz')
    await official.getByRole('option', { name: /Ayşe Yılmaz/ }).click()
    await dialog.getByRole('button', { name: 'Onayla' }).click()
    await expect(official.getByText(/Kayıt onaylandı ve .*Ayşe Yılmaz danışman olarak atandı/)).toBeVisible()
    await official.context().close()
  })

  await test.step('danışman yeni öğrencisini görür, TC maskelidir', async () => {
    const advisor = await pageAs(browser, accounts.advisor1)
    await advisor.goto(`/ogrenciler/${studentId}`)
    await expect(advisor.getByRole('heading', { name: 'Kayıt Denemesi' })).toBeVisible()
    await expect(advisor.getByText(`${tc.slice(0, 2)}*******${tc.slice(-2)}`)).toBeVisible()
    await expect(advisor.getByText(tc)).toHaveCount(0)
    await advisor.context().close()
  })

  await test.step('onaydan sonra öğrenci kimlik bilgisini (TC) değiştiremez', async () => {
    const token = await apiToken(request, { email, password })
    const me = (await (await request.get('/api/v1/me/student', { headers: bearer(token) })).json()) as {
      version: number
      personal: { firstName: string; lastName: string; birthDate: string; birthPlace: string | null; gender: string; nationality: string }
      school: { studentNumber: string; department: { id: string }; classYear: number; enrollmentDate: string }
    }
    const { firstName, lastName, birthDate, birthPlace, gender, nationality } = me.personal
    const response = await request.put('/api/v1/me/student/registration', {
      headers: bearer(token),
      data: {
        personal: { firstName, lastName, birthDate, birthPlace, gender, nationality, nationalId: nationalId() },
        school: {
          studentNumber: me.school.studentNumber,
          departmentId: me.school.department.id,
          classYear: me.school.classYear,
          enrollmentDate: me.school.enrollmentDate,
        },
        version: me.version,
      },
    })
    expect(response.status()).toBe(403)
    expect(((await response.json()) as { code: string }).code).toBe('student.registration_locked')

    // Arayüzde de kimlik bilgileri için düzenleme düğmesi yoktur, iletişim bilgileri için vardır
    const student = await pageAs(browser, { email, password })
    await expect(student.getByRole('button', { name: 'Düzenle' })).toHaveCount(2)
    await student.context().close()
  })
})
