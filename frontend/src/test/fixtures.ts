import type { ImportDto, PagedResultOfStudentListItemDto, StudentDetailDto, StudentListItemDto } from '../api/types.gen'

/** Testlerde kullanılan örnek API yanıtları (gerçek kişiler değildir). */

const department = {
  id: '10000000-0000-0000-0000-000000000001',
  name: 'Bilgisayar Mühendisliği',
  code: 'BLM',
  facultyId: '20000000-0000-0000-0000-000000000001',
  facultyName: 'Mühendislik Fakültesi',
}

export const faculties = [
  {
    id: department.facultyId,
    name: department.facultyName,
    isActive: true,
    departments: [{ id: department.id, name: department.name, code: department.code, isActive: true }],
  },
]

export function studentDetail(overrides: Partial<StudentDetailDto> = {}): StudentDetailDto {
  return {
    id: '30000000-0000-0000-0000-000000000001',
    email: 'zeynep.kaya@ogr.test.local',
    personal: {
      firstName: 'Zeynep',
      lastName: 'Kaya',
      nationalId: '10000000146',
      nationalIdMasked: false,
      birthDate: '2004-05-17',
      birthPlace: 'Ankara',
      gender: 'Female',
      nationality: 'TR',
    },
    school: { studentNumber: '2024001', department, classYear: 2, enrollmentDate: '2024-09-15' },
    contact: {
      phone: '+905321234567',
      address: { city: 'Ankara', district: 'Çankaya', addressLine: 'Örnek Mah. 1. Sok. No: 2', postalCode: '06100' },
      guardians: [
        {
          id: '40000000-0000-0000-0000-000000000001',
          relationship: 'Mother',
          fullName: 'Elif Kaya',
          phone: '+905301112233',
          email: null,
          isEmergencyContact: true,
        },
      ],
      isComplete: true,
    },
    academicStatus: 'Active',
    registration: {
      status: 'Approved',
      submittedAt: '2026-09-01T08:00:00Z',
      reviewedAt: '2026-09-02T08:00:00Z',
      rejectionReason: null,
      kvkkConsentVersion: '2026-10',
      kvkkConsentedAt: '2026-09-01T08:00:00Z',
    },
    currentAdvisor: { id: '50000000-0000-0000-0000-000000000001', fullName: 'Dr. Öğr. Üyesi Ayşe Yılmaz', email: 'danisman@test.local' },
    createdAt: '2026-09-01T08:00:00Z',
    updatedAt: '2026-09-02T08:00:00Z',
    version: 7,
    ...overrides,
  }
}

export function studentListItem(overrides: Partial<StudentListItemDto> = {}): StudentListItemDto {
  return {
    id: '30000000-0000-0000-0000-000000000001',
    studentNumber: '2024001',
    firstName: 'Zeynep',
    lastName: 'Kaya',
    email: 'zeynep.kaya@ogr.test.local',
    departmentName: department.name,
    departmentCode: department.code,
    classYear: 2,
    academicStatus: 'Active',
    registrationStatus: 'Approved',
    submittedAt: '2026-09-01T08:00:00Z',
    currentAdvisor: null,
    ...overrides,
  }
}

export const page = <T>(items: T[]): { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number } => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  totalPages: 1,
})

export const studentPage = (items: StudentListItemDto[]): PagedResultOfStudentListItemDto => page(items)

export function importDto(overrides: Partial<ImportDto> = {}): ImportDto {
  return {
    id: '60000000-0000-0000-0000-000000000001',
    source: 'Mock',
    status: 'Ready',
    requestedBy: 'Okan Yetkili',
    requestedAt: '2026-10-09T08:00:00Z',
    readyAt: '2026-10-09T08:00:05Z',
    expiresAt: '2026-10-09T09:00:05Z',
    commitRequestedBy: null,
    commitRequestedAt: null,
    completedAt: null,
    failureReason: null,
    totalRows: 29,
    processedRows: 0,
    counts: { total: 29, create: 12, update: 5, unchanged: 4, pendingRegistration: 1, conflict: 2, invalid: 4, ignored: 1, applied: 0, failed: 0 },
    version: 3,
    ...overrides,
  }
}
