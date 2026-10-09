import { expect, test } from '@playwright/test'
import { assignAdvisor, createNote, createStudent } from '../support/api'
import { apiToken, bearer, pageAs } from '../support/auth'
import { accounts } from '../support/env'

/**
 * Yetki sınırları gerçek sistemde: kontroller backend'de yapıldığı için doğrudan API'ye giden istekler de reddedilmeli.
 * (Arayüzde bir düğmenin gizlenmesi güvenlik sayılmaz.)
 */
test.describe('Yetki sınırları', () => {
  test('rol politikası: her rol yalnızca kendi uç noktalarına girebilir', async ({ request }) => {
    const student = await apiToken(request, accounts.student1)
    const advisor = await apiToken(request, accounts.advisor1)
    const official = await apiToken(request, accounts.official)

    const cases: { who: string; token: string | null; method: 'get' | 'post'; url: string; status: number }[] = [
      { who: 'girişsiz', token: null, method: 'get', url: '/api/v1/students', status: 401 },
      { who: 'girişsiz', token: null, method: 'get', url: '/api/v1/me/student', status: 401 },
      { who: 'öğrenci', token: student, method: 'get', url: '/api/v1/students', status: 403 },
      { who: 'öğrenci', token: student, method: 'get', url: '/api/v1/advisors', status: 403 },
      { who: 'danışman', token: advisor, method: 'get', url: '/api/v1/admin/dashboard', status: 403 },
      { who: 'danışman', token: advisor, method: 'get', url: '/api/v1/users', status: 403 },
      { who: 'danışman', token: advisor, method: 'post', url: '/api/v1/imports/school-registry', status: 403 },
      { who: 'Okul Yetkilisi', token: official, method: 'get', url: '/api/v1/admin/audit-logs', status: 403 },
      { who: 'Okul Yetkilisi', token: official, method: 'get', url: '/api/v1/users', status: 403 },
    ]
    for (const item of cases) {
      const response = await request[item.method](item.url, { headers: item.token ? bearer(item.token) : {}, data: item.method === 'post' ? {} : undefined })
      expect(response.status(), `${item.who} → ${item.method.toUpperCase()} ${item.url}`).toBe(item.status)
    }
  })

  test('danışman başka danışmanın öğrencisini ve notlarını göremez, öğrenci atayamaz', async ({ request }) => {
    const official = await apiToken(request, accounts.official)
    const advisor1 = await apiToken(request, accounts.advisor1)
    const advisor2 = await apiToken(request, accounts.advisor2)
    const student = await createStudent(request, official)
    await assignAdvisor(request, official, student.id, accounts.advisor1.email)

    const detail = await request.get(`/api/v1/students/${student.id}`, { headers: bearer(advisor2) })
    expect(detail.status()).toBe(403)
    expect(((await detail.json()) as { code: string }).code).toBe('student.access_denied')
    expect((await request.get(`/api/v1/students/${student.id}/notes`, { headers: bearer(advisor2) })).status()).toBe(403)

    // Listede de görünmez
    const list = (await (await request.get(`/api/v1/students?search=${student.school.studentNumber}`, { headers: bearer(advisor2) })).json()) as {
      totalCount: number
    }
    expect(list.totalCount).toBe(0)

    // Danışman öğrenciyi kendine ya da başkasına aktaramaz
    const transfer = await request.put(`/api/v1/students/${student.id}/advisor`, {
      headers: bearer(advisor1),
      data: { advisorId: '00000000-0000-0000-0000-000000000000', reason: 'deneme' },
    })
    expect(transfer.status()).toBe(403)

    // Kendi öğrencisinin TC'si maskeli gelir
    const own = (await (await request.get(`/api/v1/students/${student.id}`, { headers: bearer(advisor1) })).json()) as {
      personal: { nationalId: string; nationalIdMasked: boolean }
    }
    expect(own.personal.nationalIdMasked).toBe(true)
    expect(own.personal.nationalId).toMatch(/^\d{2}\*{7}\d{2}$/)
  })

  test('Admin ve Okul Yetkilisi not içeriğini okuyamaz', async ({ request }) => {
    const official = await apiToken(request, accounts.official)
    const admin = await apiToken(request, accounts.admin)
    const advisor = await apiToken(request, accounts.advisor1)
    const student = await createStudent(request, official)
    await assignAdvisor(request, official, student.id, accounts.advisor1.email)
    await createNote(request, advisor, student.id, 'Gizli konu', 'Gizli içerik')

    for (const token of [official, admin]) {
      expect((await request.get(`/api/v1/students/${student.id}/notes`, { headers: bearer(token) })).status()).toBe(403)
    }
  })

  test('aktarmadan sonra notlar yeni danışmana geçer, eski danışman 403 alır', async ({ browser, request }) => {
    const official = await apiToken(request, accounts.official)
    const advisor1 = await apiToken(request, accounts.advisor1)
    const student = await createStudent(request, official, 'Aktarma')
    await assignAdvisor(request, official, student.id, accounts.advisor1.email)
    await createNote(request, advisor1, student.id, 'İlk görüşme', 'Ders seçimi konuşuldu.')

    await test.step('Öğrenci İşleri arayüzden öğrenciyi aktarır', async () => {
      const page = await pageAs(browser, accounts.official)
      await page.goto(`/ogrenciler/${student.id}`)
      await page.getByRole('button', { name: 'Danışmanı değiştir' }).click()
      const dialog = page.getByRole('dialog', { name: 'Danışmanı değiştir (aktar)' })
      await dialog.getByRole('combobox', { name: 'Yeni danışman' }).fill('Demir')
      await page.getByRole('option', { name: /Mehmet Demir/ }).click()
      await dialog.getByLabel('Aktarma gerekçesi').fill('Bölüm değişikliği nedeniyle aktarıldı.')
      await dialog.getByRole('button', { name: 'Aktar' }).click()
      await expect(page.getByText(/Öğrenci .*Mehmet Demir adlı danışmana aktarıldı/)).toBeVisible()

      // Atama geçmişi tutulur
      await page.getByRole('tab', { name: 'Danışman geçmişi' }).click()
      await expect(page.getByText('Bölüm değişikliği nedeniyle aktarıldı.')).toBeVisible()
      await page.context().close()
    })

    await test.step('eski danışman öğrenciyi ve notları göremez', async () => {
      expect((await request.get(`/api/v1/students/${student.id}`, { headers: bearer(advisor1) })).status()).toBe(403)
      expect((await request.get(`/api/v1/students/${student.id}/notes`, { headers: bearer(advisor1) })).status()).toBe(403)

      const page = await pageAs(browser, accounts.advisor1)
      await page.goto(`/ogrenciler/${student.id}`)
      await expect(page.getByText('Bu sayfayı görüntüleme yetkiniz yok')).toBeVisible()
      await expect(page.getByText('Ders seçimi konuşuldu.')).toHaveCount(0)
      await page.context().close()
    })

    await test.step('yeni danışman notu görür ama düzenleyemez', async () => {
      const page = await pageAs(browser, accounts.advisor2)
      await page.goto(`/ogrenciler/${student.id}?sekme=notlar`)
      await expect(page.getByText('Ders seçimi konuşuldu.')).toBeVisible()
      await expect(page.getByText('Salt okunur')).toBeVisible()
      await expect(page.getByRole('button', { name: 'Notu düzenle' })).toHaveCount(0)
      await page.context().close()
    })
  })

  test('rolü olmayan sayfada "yetkiniz yok" gösterilir', async ({ browser }) => {
    const page = await pageAs(browser, accounts.advisor1)
    for (const path of ['/panel', '/kullanicilar', '/aktarimlar', '/ogrenciler/yeni']) {
      await page.goto(path)
      await expect(page.getByText('Bu sayfayı görüntüleme yetkiniz yok'), path).toBeVisible()
    }
    await page.context().close()
  })
})
