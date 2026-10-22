import type { AdvisorFilter, AuditLogFilter, ImportRowFilter, Paging, StudentFilter, TrashFilter, UserFilter } from './endpoints'
import type { NoteType } from './types.gen'

/**
 * TanStack Query önbellek anahtarları. Bir kayıt değişince ilgili anahtarın önü geçersiz kılınır
 * (ör. öğrenci güncellenince ['students'] ile başlayan tüm sorgular yenilenir).
 */
export const queryKeys = {
  privacyNotice: ['privacy-notice'] as const,
  faculties: (includeInactive = false) => ['faculties', { includeInactive }] as const,
  allFaculties: ['faculties'] as const,

  me: {
    student: ['me', 'student'] as const,
    studentAdvisor: ['me', 'student-advisor'] as const,
    advisor: ['me', 'advisor'] as const,
  },

  students: {
    all: ['students'] as const,
    list: (filter: StudentFilter & Paging) => ['students', 'list', filter] as const,
    detail: (id: string) => ['students', 'detail', id] as const,
    advisorHistory: (id: string) => ['students', 'advisor-history', id] as const,
    registryMatch: (id: string) => ['students', 'registry-match', id] as const,
  },

  notes: {
    all: (studentId: string) => ['notes', studentId] as const,
    list: (studentId: string, query: Paging & { type?: NoteType }) => ['notes', studentId, query] as const,
  },

  advisors: {
    all: ['advisors'] as const,
    list: (filter: AdvisorFilter) => ['advisors', 'list', filter] as const,
    detail: (id: string) => ['advisors', 'detail', id] as const,
  },

  users: {
    all: ['users'] as const,
    list: (filter: UserFilter) => ['users', 'list', filter] as const,
  },

  imports: {
    all: ['imports'] as const,
    list: (paging: Paging) => ['imports', 'list', paging] as const,
    detail: (id: string) => ['imports', 'detail', id] as const,
    rows: (id: string, filter: ImportRowFilter) => ['imports', 'rows', id, filter] as const,
  },

  admin: {
    dashboard: ['admin', 'dashboard'] as const,
    auditLogs: (filter: AuditLogFilter) => ['admin', 'audit-logs', filter] as const,
  },

  trash: {
    all: ['trash'] as const,
    list: (filter: TrashFilter) => ['trash', 'list', filter] as const,
  },
}
