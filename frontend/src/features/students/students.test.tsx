import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, problem } from '../../test/mockApi'
import { faculties, studentDetail, studentListItem, studentPage } from '../../test/fixtures'
import { renderApp, testUsers } from '../../test/renderApp'

describe('öğrenci listesi', () => {
  it('Öğrenci İşleri tüm öğrencileri kayıt durumu ve danışmanıyla görür', async () => {
    renderApp('/ogrenciler', {
      user: testUsers.official,
      handlers: {
        'GET /api/v1/students': json(200, studentPage([studentListItem(), studentListItem({ id: 'x2', studentNumber: '2024002', firstName: 'Mert', lastName: 'Demir', registrationStatus: 'PendingApproval' })])),
      },
    })

    const table = await screen.findByRole('table', { name: 'Öğrenci listesi' })
    expect(within(table).getByText('Zeynep Kaya')).toBeInTheDocument()
    expect(within(table).getByText('Onay bekliyor')).toBeInTheDocument()
    expect(within(table).getByRole('columnheader', { name: 'Danışman' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Yeni öğrenci/ })).toBeInTheDocument()
  })

  it('danışman "Öğrencilerim" başlığını görür; kayıt durumu ve öğrenci ekleme gösterilmez', async () => {
    renderApp('/ogrenciler', { user: testUsers.advisor, handlers: { 'GET /api/v1/students': json(200, studentPage([studentListItem()])) } })

    expect(await screen.findByRole('heading', { name: 'Öğrencilerim' })).toBeInTheDocument()
    const table = await screen.findByRole('table', { name: 'Öğrenci listesi' })
    expect(within(table).queryByRole('columnheader', { name: 'Kayıt durumu' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Yeni öğrenci/ })).not.toBeInTheDocument()
  })

  it('hızlı görünüm filtresi API sorgusuna ve adres çubuğuna yansır', async () => {
    const { userEvent, api, router } = renderApp('/ogrenciler', {
      user: testUsers.official,
      handlers: { 'GET /api/v1/students': json(200, studentPage([])) },
    })

    await userEvent.click(await screen.findByRole('tab', { name: 'Onay bekleyenler' }))

    await waitFor(() => expect(api.callsTo('GET', '/api/v1/students').at(-1)?.query.get('registrationStatus')).toBe('PendingApproval'))
    expect(router.state.location.search).toBe('?registrationStatus=PendingApproval')
  })

  it('KVKK: arama metni (TC olabilir) API\'ye gönderilir ama adres çubuğuna yazılmaz', async () => {
    const { userEvent, api, router } = renderApp('/ogrenciler', {
      user: testUsers.official,
      handlers: { 'GET /api/v1/students': json(200, studentPage([])) },
    })

    await userEvent.type(await screen.findByLabelText('Ara'), '10000000146')

    await waitFor(() => expect(api.callsTo('GET', '/api/v1/students').at(-1)?.query.get('search')).toBe('10000000146'))
    expect(router.state.location.search).not.toContain('10000000146')
  })
})

describe('öğrenci detayı', () => {
  it('danışmana maskeli TC ve notlar sekmesi gösterilir; yönetim işlemleri gösterilmez', async () => {
    const student = studentDetail({ personal: { ...studentDetail().personal, nationalId: '10*******46', nationalIdMasked: true } })
    renderApp(`/ogrenciler/${student.id}`, { user: testUsers.advisor, handlers: { 'GET /api/v1/students/:id': json(200, student) } })

    expect(await screen.findByText('10*******46')).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Notlar' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Danışmanı değiştir/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Düzenle/ })).not.toBeInTheDocument()
  })

  it('başkasının öğrencisini açan danışmana "yetkiniz yok" gösterilir', async () => {
    renderApp('/ogrenciler/30000000-0000-0000-0000-000000000099', {
      user: testUsers.advisor,
      handlers: { 'GET /api/v1/students/:id': problem(403, 'student.access_denied', 'Bu öğrenci size atanmış değil.') },
    })

    expect(await screen.findByText('Bu öğrenci size atanmış değil; bilgilerini göremezsiniz.')).toBeInTheDocument()
  })

  it('Öğrenci İşleri onay bekleyen kaydı onaylarken son okunan sürümü gönderir', async () => {
    const pending = studentDetail({
      currentAdvisor: null,
      registration: { ...studentDetail().registration, status: 'PendingApproval', reviewedAt: null },
    })
    const { userEvent, api } = renderApp(`/ogrenciler/${pending.id}`, {
      user: testUsers.official,
      handlers: {
        'GET /api/v1/students/:id': json(200, pending),
        'GET /api/v1/advisors': json(200, { items: [], page: 1, pageSize: 20, totalCount: 0 }),
        'POST /api/v1/students/:id/approve': json(200, { ...pending, registration: { ...pending.registration, status: 'Approved' }, version: 8 }),
      },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Onayla' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Onayla' }))

    await waitFor(() => expect(api.callsTo('POST', `/api/v1/students/${pending.id}/approve`)).toHaveLength(1))
    expect(api.callsTo('POST', `/api/v1/students/${pending.id}/approve`)[0].body).toEqual({ advisorId: null, version: 7 })
    expect(await screen.findByText('Kayıt onaylandı.')).toBeInTheDocument()
  })
})

describe('öğrenci düzenleme', () => {
  it('kayıt bu arada başkası tarafından değiştirildiyse (409) uyarır ve güncel hali yükletir', async () => {
    const student = studentDetail()
    let version = 7
    const { userEvent, api } = renderApp(`/ogrenciler/${student.id}/duzenle`, {
      user: testUsers.official,
      handlers: {
        'GET /api/v1/faculties': json(200, faculties),
        'GET /api/v1/students/:id': () => json(200, { ...student, version }),
        'PUT /api/v1/students/:id': () => {
          version = 9
          return problem(409, 'concurrency.conflict', 'Kayıt siz düzenlerken başka biri tarafından değiştirildi.')
        },
      },
    })

    const city = await screen.findByLabelText('İl')
    await userEvent.clear(city)
    await userEvent.type(city, 'İzmir')
    await userEvent.click(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }))

    expect(await screen.findByText('Kayıt bu arada değişti')).toBeInTheDocument()
    expect(api.callsTo('PUT', `/api/v1/students/${student.id}`)[0].body).toMatchObject({ version: 7, contact: { address: { city: 'İzmir' } } })

    await userEvent.click(screen.getByRole('button', { name: 'Güncel hali yükle' }))
    await waitFor(() => expect(screen.getByLabelText('İl')).toHaveValue('Ankara'))
  })

  it('sunucunun alan hatasını ilgili alanın altında gösterir', async () => {
    const student = studentDetail()
    const { userEvent } = renderApp(`/ogrenciler/${student.id}/duzenle`, {
      user: testUsers.official,
      handlers: {
        'GET /api/v1/faculties': json(200, faculties),
        'GET /api/v1/students/:id': json(200, student),
        'PUT /api/v1/students/:id': problem(409, 'student.duplicate_student_number', 'Bu öğrenci numarası başka bir öğrencide kayıtlı.'),
      },
    })

    await screen.findByLabelText(/Öğrenci no/)
    await userEvent.click(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }))

    expect(await screen.findByText('Bu öğrenci numarası başka bir öğrencide kayıtlı.')).toBeInTheDocument()
  })
})
