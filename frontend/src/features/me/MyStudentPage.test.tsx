import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, problem } from '../../test/mockApi'
import { studentDetail } from '../../test/fixtures'
import { renderApp, testUsers } from '../../test/renderApp'

const advisorContact = {
  fullName: 'Dr. Öğr. Üyesi Ayşe Yılmaz',
  title: 'AssistantProfessor',
  email: 'danisman@test.local',
  officePhone: '+903125550011',
  officeLocation: 'B Blok 214',
  officeHours: 'Pazartesi 14:00-16:00',
  department: studentDetail().school.department,
}

describe('öğrencinin kendi sayfası', () => {
  it('iletişim bilgileri eksikse tamamlama uyarısı gösterir', async () => {
    const student = studentDetail({ contact: { phone: null, address: studentDetail().contact.address, guardians: [], isComplete: false } })
    renderApp('/bilgilerim', {
      user: testUsers.student,
      handlers: { 'GET /api/v1/me/student': json(200, student), 'GET /api/v1/me/student/advisor': json(200, advisorContact) },
    })

    expect(await screen.findByText('İletişim ve veli bilgilerinizi tamamlayın')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Şimdi tamamla' })).toBeInTheDocument()
  })

  it('kayıt onaylandıysa kimlik ve okul bilgileri düzenlenemez; iletişim bilgileri düzenlenebilir', async () => {
    renderApp('/bilgilerim', {
      user: testUsers.student,
      handlers: { 'GET /api/v1/me/student': json(200, studentDetail()), 'GET /api/v1/me/student/advisor': json(200, advisorContact) },
    })

    const identity = await screen.findByRole('region', { name: 'Kimlik bilgileri' })
    expect(identity.querySelector('button')).toBeNull()
    expect(screen.getByRole('region', { name: 'İletişim ve adres' }).querySelector('button')).not.toBeNull()
    expect(await screen.findByText('Dr. Öğr. Üyesi Ayşe Yılmaz')).toBeInTheDocument()
  })

  it('reddedilen kayıtta gerekçeyi gösterir ve yeniden gönderir', async () => {
    const rejected = studentDetail({
      currentAdvisor: null,
      registration: { ...studentDetail().registration, status: 'Rejected', rejectionReason: 'Öğrenci numaranız hatalı görünüyor.' },
    })
    const { userEvent, api } = renderApp('/bilgilerim', {
      user: testUsers.student,
      handlers: {
        'GET /api/v1/me/student': json(200, rejected),
        'POST /api/v1/me/student/resubmit': json(200, { ...rejected, registration: { ...rejected.registration, status: 'PendingApproval' } }),
      },
    })

    expect(await screen.findByText('Öğrenci numaranız hatalı görünüyor.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Yeniden gönder' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Gönder' }))

    await waitFor(() => expect(api.callsTo('POST', '/api/v1/me/student/resubmit')[0]?.body).toEqual({ version: 7 }))
    expect(await screen.findByText('Kaydınız onay bekliyor')).toBeInTheDocument()
  })

  it('danışman atanmamışsa bilgi verir', async () => {
    renderApp('/bilgilerim', {
      user: testUsers.student,
      handlers: {
        'GET /api/v1/me/student': json(200, studentDetail({ currentAdvisor: null })),
        'GET /api/v1/me/student/advisor': problem(404, 'student.no_advisor', 'Henüz bir danışman atanmadı.'),
      },
    })

    expect(await screen.findByText(/Henüz danışman atanmadı/)).toBeInTheDocument()
  })
})
