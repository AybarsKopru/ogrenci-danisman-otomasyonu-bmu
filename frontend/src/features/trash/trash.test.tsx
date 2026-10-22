import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { AuditLogDto, TrashItemDto } from '../../api/types.gen'
import { json, noContent, problem } from '../../test/mockApi'
import { page, studentDetail } from '../../test/fixtures'
import { renderApp, testUsers } from '../../test/renderApp'

const trashItem = (overrides: Partial<TrashItemDto> = {}): TrashItemDto => ({
  id: '30000000-0000-0000-0000-000000000009',
  type: 'Student',
  fullName: 'Zeynep Kaya',
  email: 'zeynep@test.local',
  detail: '233301006 · Bilgisayar Mühendisliği',
  deletedAt: '2026-10-20T09:30:00Z',
  deletedByUserId: testUsers.admin.id,
  deletedByName: 'Ada Yönetici',
  reason: 'Yanlışlıkla açılmış mükerrer kayıt',
  ...overrides,
})

describe('öğrenci silme', () => {
  it('Admin gerekçe yazmadan silemez; silince son okunan sürüm gönderilir ve listeye dönülür', async () => {
    const student = studentDetail()
    const { userEvent, api, router } = renderApp(`/ogrenciler/${student.id}`, {
      user: testUsers.admin,
      handlers: {
        'GET /api/v1/students/:id': json(200, student),
        'POST /api/v1/trash/students/:id': noContent(),
        'GET /api/v1/students': json(200, page([])),
      },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Sil' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Çöp kutusuna taşı' }))
    expect(within(dialog).getByText('Gerekçe en az 10 karakter olmalı.')).toBeInTheDocument()
    expect(api.callsTo('POST', `/api/v1/trash/students/${student.id}`)).toHaveLength(0)

    await userEvent.type(within(dialog).getByLabelText(/Silme gerekçesi/), 'Mükerrer kayıt açılmış')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Çöp kutusuna taşı' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/ogrenciler'))
    expect(api.callsTo('POST', `/api/v1/trash/students/${student.id}`)[0].body).toEqual({ reason: 'Mükerrer kayıt açılmış', version: student.version })
  })

  it('Okul Yetkilisi silme düğmesini görmez (silme yalnızca Admin\'de)', async () => {
    const student = studentDetail()
    renderApp(`/ogrenciler/${student.id}`, { user: testUsers.official, handlers: { 'GET /api/v1/students/:id': json(200, student) } })

    expect(await screen.findByRole('link', { name: /Düzenle/ })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Sil' })).not.toBeInTheDocument()
  })
})

describe('çöp kutusu', () => {
  it('silinenleri kim, ne zaman, neden sildi bilgisiyle listeler ve geri alır', async () => {
    const item = trashItem()
    const { userEvent, api } = renderApp('/cop-kutusu', {
      user: testUsers.admin,
      handlers: {
        'GET /api/v1/trash': json(200, page([item])),
        'POST /api/v1/trash/students/:id/restore': noContent(),
      },
    })

    const table = await screen.findByRole('table', { name: 'Silinmiş öğrenciler' })
    expect(within(table).getByText('Zeynep Kaya')).toBeInTheDocument()
    expect(within(table).getByText('Ada Yönetici')).toBeInTheDocument()
    expect(within(table).getByText('Yanlışlıkla açılmış mükerrer kayıt')).toBeInTheDocument()

    await userEvent.click(within(table).getByRole('button', { name: 'Zeynep Kaya geri al' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Geri al' }))

    await waitFor(() => expect(api.callsTo('POST', `/api/v1/trash/students/${item.id}/restore`)).toHaveLength(1))
    expect(await screen.findByText(/Zeynep Kaya geri alındı/)).toBeInTheDocument()
  })

  it('danışmanlar sekmesi adres çubuğuna yazılır; arama metni yazılmaz', async () => {
    const { userEvent, api, router } = renderApp('/cop-kutusu', {
      user: testUsers.admin,
      handlers: { 'GET /api/v1/trash': json(200, page([])) },
    })

    await userEvent.click(await screen.findByRole('tab', { name: 'Danışmanlar' }))
    await userEvent.type(screen.getByLabelText('Ara'), 'Yılmaz')

    await waitFor(() => expect(api.callsTo('GET', '/api/v1/trash').at(-1)?.query.get('search')).toBe('Yılmaz'))
    expect(api.callsTo('GET', '/api/v1/trash').at(-1)?.query.get('type')).toBe('Advisor')
    expect(router.state.location.search).toBe('?tur=danisman')
  })

  it('aktif öğrencisi olan danışman silinmek istenirse sunucunun açıklaması gösterilir', async () => {
    const advisor = {
      id: '40000000-0000-0000-0000-000000000001',
      userId: '40000000-0000-0000-0000-000000000002',
      fullName: 'Dr. Öğr. Üyesi Ali Veli',
      title: 'AssistantProfessor',
      firstName: 'Ali',
      lastName: 'Veli',
      email: 'ali@test.local',
      department: { id: 'd1', name: 'Bilgisayar Mühendisliği', code: 'BM', facultyId: 'f1', facultyName: 'Mühendislik' },
      activeStudentCount: 0,
      isActive: true,
    }
    const { userEvent } = renderApp('/danismanlar', {
      user: testUsers.admin,
      handlers: {
        'GET /api/v1/advisors': json(200, page([advisor])),
        'GET /api/v1/advisors/:id': json(200, { ...advisor, officePhone: null, officeLocation: null, officeHours: null, version: 7 }),
        'POST /api/v1/trash/advisors/:id': problem(409, 'trash.advisor_has_students', 'Bu danışmanın 2 aktif öğrencisi var.'),
      },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Dr. Öğr. Üyesi Ali Veli sil' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText(/Silme gerekçesi/), 'Kurumdan ayrıldı, hesabı kapanacak')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Çöp kutusuna taşı' }))

    expect(await within(dialog).findByText(/Bu danışmanın 2 aktif öğrencisi var/)).toBeInTheDocument()
  })
})

describe('log kayıtları', () => {
  const log: AuditLogDto = {
    id: 42,
    timestamp: '2026-10-20T09:30:00Z',
    category: 'DataChange',
    action: 'Updated',
    tableName: 'Students',
    recordId: '30000000-0000-0000-0000-000000000001',
    userId: testUsers.official.id,
    userName: 'Okan Yetkili',
    userEmail: 'yetkili@test.local',
    subjectStudentId: '30000000-0000-0000-0000-000000000001',
    ipAddress: '10.0.0.5',
    traceId: 'trace-1',
    oldValues: { Phone: '+905551112233' },
    newValues: { Phone: '+905559998877' },
    recordLabel: 'Zeynep Kaya (233301006)',
    changes: [
      { field: 'Phone', label: 'Telefon', oldValue: '+905551112233', newValue: '+905559998877' },
      { field: 'AcademicStatus', label: 'Akademik durum', oldValue: 'Aktif', newValue: 'Kayıt dondurdu' },
    ],
  }

  it('listede kaydın adı ve neyin değiştiği, ayrıntıda Türkçe alan adlarıyla eski/yeni değer görünür', async () => {
    const { userEvent } = renderApp('/loglar', { user: testUsers.admin, handlers: { 'GET /api/v1/admin/audit-logs': json(200, page([log])) } })

    const table = await screen.findByRole('table', { name: 'Log kayıtları' })
    expect(within(table).getByText('Zeynep Kaya (233301006)')).toBeInTheDocument()
    expect(within(table).getByText('Telefon, Akademik durum değişti')).toBeInTheDocument()

    await userEvent.click(within(table).getByText('Okan Yetkili'))
    const changes = await screen.findByRole('table', { name: 'Değişen alanlar' })
    const row = within(changes).getByRole('row', { name: /Akademik durum/ })
    expect(within(row).getByText('Aktif')).toBeInTheDocument()
    expect(within(row).getByText('Kayıt dondurdu')).toBeInTheDocument()
  })

  it('işlemi yapan kişiye göre filtreler ve filtrelenmiş logları Excel olarak indirir', async () => {
    // jsdom'da dosya indirme yok: indirilen dosyanın tarayıcıya verildiği taklit edilir
    const createObjectURL = vi.fn(() => 'blob:test')
    Object.assign(URL, { createObjectURL, revokeObjectURL: vi.fn() })
    const { userEvent, api, router } = renderApp('/loglar', {
      user: testUsers.admin,
      handlers: {
        'GET /api/v1/admin/audit-logs': json(200, page([log])),
        'GET /api/v1/users': json(200, page([{ ...testUsers.official, roles: ['SchoolOfficial'], isActive: true, emailConfirmed: true, createdAt: '2026-10-01T00:00:00Z', lastLoginAt: null }])),
        'GET /api/v1/admin/audit-logs/export': () => new Response('excel', { status: 200, headers: { 'Content-Disposition': 'attachment; filename=log-kayitlari.xlsx' } }),
      },
    })

    await userEvent.type(await screen.findByLabelText('İşlemi yapan kişi'), 'Okan')
    await userEvent.click(await screen.findByRole('option', { name: /Okan Yetkili/ }))
    await waitFor(() => expect(router.state.location.search).toBe(`?userId=${testUsers.official.id}`))
    expect(screen.getByText('Kullanıcı: Okan Yetkili')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: "Excel'e aktar" }))

    await waitFor(() => expect(api.callsTo('GET', '/api/v1/admin/audit-logs/export')).toHaveLength(1))
    const query = api.callsTo('GET', '/api/v1/admin/audit-logs/export')[0].query
    expect(query.get('userId')).toBe(testUsers.official.id)
    expect(query.has('page')).toBe(false)
    await waitFor(() => expect(createObjectURL).toHaveBeenCalled())
  })
})
