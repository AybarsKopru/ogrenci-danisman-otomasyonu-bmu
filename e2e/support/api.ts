import { expect, type APIRequestContext } from '@playwright/test'
import { bearer } from './auth'
import { nationalId, studentNumber, uniqueEmail } from './data'

/**
 * Testlerin ön hazırlığını (öğrenci açma, danışman atama, not ekleme) arayüz yerine doğrudan API ile yapar.
 * Böylece her test kendi verisini oluşturur: testler birbirine ve demo verisine bağlı kalmaz, tekrar çalıştırılabilir.
 */

export interface StudentDetail {
  id: string
  email: string
  version: number
  personal: { firstName: string; lastName: string; nationalId: string; nationalIdMasked: boolean }
  school: { studentNumber: string }
  registration: { status: string }
  currentAdvisor: { id: string; fullName: string } | null
}

interface Faculty {
  id: string
  name: string
  departments: { id: string; code: string }[]
}

async function ok<T>(response: Awaited<ReturnType<APIRequestContext['get']>>, what: string): Promise<T> {
  expect(response.ok(), `${what}: HTTP ${response.status()} ${await response.text()}`).toBeTruthy()
  return (await response.json()) as T
}

export async function departmentId(request: APIRequestContext, token: string, code = 'BLM'): Promise<string> {
  const faculties = await ok<Faculty[]>(await request.get('/api/v1/faculties', { headers: bearer(token) }), 'Fakülte listesi')
  const department = faculties.flatMap((faculty) => faculty.departments).find((d) => d.code === code)
  expect(department, `${code} kodlu bölüm`).toBeTruthy()
  return department!.id
}

export async function advisorIdByEmail(request: APIRequestContext, token: string, email: string): Promise<string> {
  const page = await ok<{ items: { id: string; email: string }[] }>(
    await request.get(`/api/v1/advisors?search=${encodeURIComponent(email)}`, { headers: bearer(token) }),
    'Danışman listesi',
  )
  const advisor = page.items.find((item) => item.email === email)
  expect(advisor, `${email} danışmanı`).toBeTruthy()
  return advisor!.id
}

/** Öğrenci İşleri yetkisiyle onaylı yeni bir öğrenci açar (rastgele, gerçek kişiye ait olmayan verilerle). */
export async function createStudent(request: APIRequestContext, staffToken: string, firstName = 'Deneme'): Promise<StudentDetail> {
  const body = {
    email: uniqueEmail('ogrenci'),
    personal: {
      firstName,
      lastName: 'Testoğlu',
      nationalId: nationalId(),
      birthDate: '2005-05-15',
      birthPlace: 'Ankara',
      gender: 'Female',
      nationality: 'TR',
    },
    school: { studentNumber: studentNumber(), departmentId: await departmentId(request, staffToken), classYear: 1, enrollmentDate: '2025-09-15' },
    contact: {
      phone: '05321112233',
      address: { city: 'Ankara', district: 'Çankaya', addressLine: null, postalCode: null },
      guardians: [{ relationship: 'Mother', fullName: 'Veli Testoğlu', phone: '05324445566', email: null, isEmergencyContact: true }],
    },
  }
  return ok<StudentDetail>(await request.post('/api/v1/students', { headers: bearer(staffToken), data: body }), 'Öğrenci ekleme')
}

/** Öğrenciye danışman atar veya öğrenciyi başka danışmana aktarır. */
export async function assignAdvisor(request: APIRequestContext, staffToken: string, studentId: string, advisorEmail: string, reason = 'Uçtan uca test') {
  const advisorId = await advisorIdByEmail(request, staffToken, advisorEmail)
  await ok(await request.put(`/api/v1/students/${studentId}/advisor`, { headers: bearer(staffToken), data: { advisorId, reason } }), 'Danışman atama')
}

export async function createNote(request: APIRequestContext, advisorToken: string, studentId: string, subject: string, content: string) {
  return ok<{ id: string }>(
    await request.post(`/api/v1/students/${studentId}/notes`, {
      headers: bearer(advisorToken),
      data: { type: 'General', meetingDate: null, subject, content },
    }),
    'Not ekleme',
  )
}
