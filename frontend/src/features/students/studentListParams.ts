import { AcademicStatusValues, RegistrationStatusValues, type AcademicStatus, type RegistrationStatus } from '../../api/types.gen'
import { StudentSortValues, type StudentFilter, type StudentSort } from '../../api/endpoints'

/**
 * Öğrenci listesi filtreleri adres çubuğunda tutulur (geri tuşu ve bağlantı paylaşımı çalışsın).
 * Arama metni bilinçli olarak adres çubuğuna yazılmaz: TC kimlik no olabilir (KVKK).
 */
export interface StudentListState {
  filter: Omit<StudentFilter, 'search'>
  page: number
  pageSize: number
}

export const PAGE_SIZES = [20, 50, 100]

const oneOf = <T extends string>(values: readonly T[], value: string | null): T | undefined =>
  value !== null && (values as readonly string[]).includes(value) ? (value as T) : undefined

const positiveInt = (value: string | null, fallback: number) => {
  const parsed = Number(value)
  return Number.isInteger(parsed) && parsed > 0 ? parsed : fallback
}

export function readListState(params: URLSearchParams): StudentListState {
  const classYear = params.get('classYear')
  const hasAdvisor = params.get('hasAdvisor')
  const pageSize = positiveInt(params.get('pageSize'), 20)
  return {
    filter: {
      facultyId: params.get('facultyId') ?? undefined,
      departmentId: params.get('departmentId') ?? undefined,
      classYear: classYear !== null && /^[0-7]$/.test(classYear) ? Number(classYear) : undefined,
      academicStatus: oneOf<AcademicStatus>(AcademicStatusValues, params.get('academicStatus')),
      registrationStatus: oneOf<RegistrationStatus>(RegistrationStatusValues, params.get('registrationStatus')),
      advisorId: params.get('advisorId') ?? undefined,
      hasAdvisor: hasAdvisor === 'true' ? true : hasAdvisor === 'false' ? false : undefined,
      sort: oneOf<StudentSort>(StudentSortValues, params.get('sort')),
    },
    page: positiveInt(params.get('page'), 1),
    pageSize: PAGE_SIZES.includes(pageSize) ? pageSize : 20,
  }
}

/** Filtreyi adres çubuğu parametrelerine çevirir; boş değerler yazılmaz. */
export function writeListState(state: StudentListState): URLSearchParams {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(state.filter)) {
    if (value !== undefined && value !== null && value !== '') params.set(key, String(value))
  }
  if (state.page > 1) params.set('page', String(state.page))
  if (state.pageSize !== 20) params.set('pageSize', String(state.pageSize))
  return params
}

/** Öğrenci İşleri'nin hızlı görünümleri */
export const quickViews = [
  { key: 'all', label: 'Tümü', filter: {} },
  { key: 'pending', label: 'Onay bekleyenler', filter: { registrationStatus: 'PendingApproval' } },
  { key: 'no-advisor', label: 'Danışmanı olmayanlar', filter: { registrationStatus: 'Approved', hasAdvisor: false } },
  { key: 'rejected', label: 'Reddedilenler', filter: { registrationStatus: 'Rejected' } },
] as const satisfies readonly { key: string; label: string; filter: Partial<StudentFilter> }[]

export function activeQuickView(filter: StudentListState['filter']) {
  const view = quickViews.find(
    (candidate) =>
      candidate.key !== 'all' &&
      (candidate.filter as Partial<StudentFilter>).registrationStatus === filter.registrationStatus &&
      (candidate.filter as Partial<StudentFilter>).hasAdvisor === filter.hasAdvisor,
  )
  if (view) return view.key
  return filter.registrationStatus === undefined && filter.hasAdvisor === undefined ? 'all' : false
}

export const sortOptions: { value: StudentSort; label: string }[] = [
  { value: 'name', label: 'Soyada göre (A-Z)' },
  { value: '-name', label: 'Soyada göre (Z-A)' },
  { value: 'studentNumber', label: 'Öğrenci no (artan)' },
  { value: '-studentNumber', label: 'Öğrenci no (azalan)' },
  { value: 'classYear', label: 'Sınıf (artan)' },
  { value: '-classYear', label: 'Sınıf (azalan)' },
  { value: '-submittedAt', label: 'Kayıt tarihi (en yeni)' },
  { value: 'submittedAt', label: 'Kayıt tarihi (en eski)' },
]
