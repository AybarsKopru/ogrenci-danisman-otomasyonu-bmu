import { download, request } from './http'
import type * as T from './types.gen'

/**
 * Backend uç noktaları (/api/v1). İstek ve yanıt tipleri API sözleşmesinden üretilir (types.gen.ts);
 * backend bir alanı değiştirirse TypeScript derlemesi burada ve kullanıldığı ekranlarda hata verir.
 */

export interface Paging {
  page?: number
  pageSize?: number
}

export interface StudentFilter {
  search?: string
  facultyId?: string
  departmentId?: string
  classYear?: number
  academicStatus?: T.AcademicStatus
  registrationStatus?: T.RegistrationStatus
  advisorId?: string
  hasAdvisor?: boolean
  sort?: StudentSort
}

export const StudentSortValues = ['name', '-name', 'studentNumber', '-studentNumber', 'submittedAt', '-submittedAt', 'classYear', '-classYear'] as const
export type StudentSort = (typeof StudentSortValues)[number]

export type ExportFormat = 'xlsx' | 'pdf'

export interface AdvisorFilter extends Paging {
  search?: string
  facultyId?: string
  departmentId?: string
}

export interface UserFilter extends Paging {
  search?: string
  role?: string
  isActive?: boolean
}

export interface AuditLogFilter extends Paging {
  from?: string
  to?: string
  category?: T.AuditCategory
  action?: string
  tableName?: string
  recordId?: string
  userId?: string
  subjectStudentId?: string
}

export interface TrashFilter extends Paging {
  type: T.TrashItemType
  search?: string
}

export interface ImportRowFilter extends Paging {
  action?: T.ImportRowAction
  outcome?: T.ImportRowOutcome
}

const id = (value: string) => encodeURIComponent(value)

export const authApi = {
  login: (body: T.LoginRequest) => request<T.AuthResponse>('POST', '/auth/login', { body, anonymous: true }),
  logout: () => request<void>('POST', '/auth/logout', { anonymous: true }),
  me: () => request<T.UserInfo>('GET', '/auth/me'),
  changePassword: (body: T.ChangePasswordRequest) => request<T.AuthResponse>('POST', '/auth/change-password', { body }),
  forgotPassword: (body: T.ForgotPasswordRequest) => request<void>('POST', '/auth/forgot-password', { body, anonymous: true }),
  resetPassword: (body: T.ResetPasswordRequest) => request<void>('POST', '/auth/reset-password', { body, anonymous: true }),
  confirmEmail: (body: T.ConfirmEmailRequest) => request<void>('POST', '/auth/confirm-email', { body, anonymous: true }),
  resendConfirmation: (body: T.ResendConfirmationRequest) =>
    request<void>('POST', '/auth/resend-confirmation', { body, anonymous: true }),
  acceptInvitation: (body: T.AcceptInvitationRequest) =>
    request<T.AuthResponse>('POST', '/auth/accept-invitation', { body, anonymous: true }),
}

export const publicApi = {
  register: (body: T.RegisterStudentRequest) => request<T.RegistrationResponse>('POST', '/registrations', { body, anonymous: true }),
  privacyNotice: () => request<T.PrivacyNoticeDto>('GET', '/legal/kvkk', { anonymous: true }),
  faculties: (includeInactive = false) =>
    request<T.FacultyDto[]>('GET', '/faculties', { query: { includeInactive: includeInactive || undefined } }),
}

export const meApi = {
  student: () => request<T.StudentDetailDto>('GET', '/me/student'),
  updateContact: (body: T.UpdateMyContactRequest) => request<T.StudentDetailDto>('PUT', '/me/student/contact', { body }),
  updateRegistration: (body: T.UpdateMyRegistrationRequest) =>
    request<T.StudentDetailDto>('PUT', '/me/student/registration', { body }),
  resubmit: (body: T.ResubmitRegistrationRequest) => request<T.StudentDetailDto>('POST', '/me/student/resubmit', { body }),
  studentAdvisor: () => request<T.AdvisorContactDto>('GET', '/me/student/advisor'),
  advisorProfile: () => request<T.AdvisorDetailDto>('GET', '/me/advisor'),
  updateAdvisorProfile: (body: T.UpdateMyAdvisorProfileRequest) => request<T.AdvisorDetailDto>('PUT', '/me/advisor', { body }),
}

export const studentsApi = {
  list: (filter: StudentFilter & Paging) =>
    request<T.PagedResultOfStudentListItemDto>('GET', '/students', { query: { ...filter } }),
  get: (studentId: string) => request<T.StudentDetailDto>('GET', `/students/${id(studentId)}`),
  create: (body: T.CreateStudentRequest) => request<T.StudentDetailDto>('POST', '/students', { body }),
  update: (studentId: string, body: T.UpdateStudentRequest) =>
    request<T.StudentDetailDto>('PUT', `/students/${id(studentId)}`, { body }),
  approve: (studentId: string, body: T.ApproveStudentRequest) =>
    request<T.StudentDetailDto>('POST', `/students/${id(studentId)}/approve`, { body }),
  reject: (studentId: string, body: T.RejectStudentRequest) =>
    request<T.StudentDetailDto>('POST', `/students/${id(studentId)}/reject`, { body }),
  changeAcademicStatus: (studentId: string, body: T.ChangeAcademicStatusRequest) =>
    request<T.StudentDetailDto>('PUT', `/students/${id(studentId)}/academic-status`, { body }),
  assignAdvisor: (studentId: string, body: T.AssignAdvisorRequest) =>
    request<T.AdvisorRef>('PUT', `/students/${id(studentId)}/advisor`, { body }),
  advisorHistory: (studentId: string) =>
    request<T.AssignmentHistoryItemDto[]>('GET', `/students/${id(studentId)}/advisor-history`),
  registryMatch: (studentId: string) => request<T.RegistryMatchDto>('GET', `/students/${id(studentId)}/registry-match`),
  export: (filter: StudentFilter, format: ExportFormat) =>
    download('/students/export', { ...filter, format }, `ogrenciler.${format}`),
}

export const notesApi = {
  list: (studentId: string, query: Paging & { type?: T.NoteType }) =>
    request<T.PagedResultOfNoteDto>('GET', `/students/${id(studentId)}/notes`, { query: { ...query } }),
  create: (studentId: string, body: T.CreateNoteRequest) =>
    request<T.NoteDto>('POST', `/students/${id(studentId)}/notes`, { body }),
  update: (studentId: string, noteId: string, body: T.UpdateNoteRequest) =>
    request<T.NoteDto>('PUT', `/students/${id(studentId)}/notes/${id(noteId)}`, { body }),
  remove: (studentId: string, noteId: string, version: number) =>
    request<void>('DELETE', `/students/${id(studentId)}/notes/${id(noteId)}`, { query: { version } }),
}

export const advisorsApi = {
  list: (filter: AdvisorFilter) => request<T.PagedResultOfAdvisorListItemDto>('GET', '/advisors', { query: { ...filter } }),
  get: (advisorId: string) => request<T.AdvisorDetailDto>('GET', `/advisors/${id(advisorId)}`),
  create: (body: T.CreateAdvisorRequest) => request<T.AdvisorDetailDto>('POST', '/advisors', { body }),
  update: (advisorId: string, body: T.UpdateAdvisorRequest) =>
    request<T.AdvisorDetailDto>('PUT', `/advisors/${id(advisorId)}`, { body }),
}

export const usersApi = {
  list: (filter: UserFilter) => request<T.PagedResultOfUserListItemDto>('GET', '/users', { query: { ...filter } }),
  createStaff: (body: T.CreateStaffUserRequest) => request<T.UserListItemDto>('POST', '/users', { body }),
  deactivate: (userId: string) => request<void>('POST', `/users/${id(userId)}/deactivate`),
  activate: (userId: string) => request<void>('POST', `/users/${id(userId)}/activate`),
  sendPasswordReset: (userId: string) => request<void>('POST', `/users/${id(userId)}/password-reset`),
}

export const organizationApi = {
  createFaculty: (body: T.CreateFacultyRequest) => request<T.FacultyDto>('POST', '/faculties', { body }),
  updateFaculty: (facultyId: string, body: T.UpdateFacultyRequest) =>
    request<void>('PUT', `/faculties/${id(facultyId)}`, { body }),
  createDepartment: (body: T.CreateDepartmentRequest) => request<T.DepartmentDto>('POST', '/departments', { body }),
  updateDepartment: (departmentId: string, body: T.UpdateDepartmentRequest) =>
    request<void>('PUT', `/departments/${id(departmentId)}`, { body }),
}

export const importsApi = {
  start: () => request<T.ImportDto>('POST', '/imports/school-registry'),
  list: (paging: Paging) => request<T.PagedResultOfImportDto>('GET', '/imports', { query: { ...paging } }),
  get: (importId: string) => request<T.ImportDto>('GET', `/imports/${id(importId)}`),
  rows: (importId: string, filter: ImportRowFilter) =>
    request<T.PagedResultOfImportRowDto>('GET', `/imports/${id(importId)}/rows`, { query: { ...filter } }),
  commit: (importId: string, body: T.CommitImportRequest) => request<T.ImportDto>('POST', `/imports/${id(importId)}/commit`, { body }),
  cancel: (importId: string, body: T.CancelImportRequest) => request<T.ImportDto>('POST', `/imports/${id(importId)}/cancel`, { body }),
}

export const adminApi = {
  dashboard: () => request<T.DashboardDto>('GET', '/admin/dashboard'),
  auditLogs: (filter: AuditLogFilter) => request<T.PagedResultOfAuditLogDto>('GET', '/admin/audit-logs', { query: { ...filter } }),
  auditLog: (logId: number) => request<T.AuditLogDto>('GET', `/admin/audit-logs/${logId}`),
  exportAuditLogs: (filter: AuditLogFilter) =>
    download('/admin/audit-logs/export', { ...filter, page: undefined, pageSize: undefined }, 'log-kayitlari.xlsx'),
}

/** Öğrenci/danışman silme (yalnızca Admin): kayıt çöp kutusuna taşınır, geri alınabilir. */
export const trashApi = {
  list: (filter: TrashFilter) => request<T.PagedResultOfTrashItemDto>('GET', '/trash', { query: { ...filter } }),
  moveStudent: (studentId: string, body: T.MoveToTrashRequest) =>
    request<void>('POST', `/trash/students/${id(studentId)}`, { body }),
  restoreStudent: (studentId: string) => request<void>('POST', `/trash/students/${id(studentId)}/restore`),
  moveAdvisor: (advisorId: string, body: T.MoveToTrashRequest) =>
    request<void>('POST', `/trash/advisors/${id(advisorId)}`, { body }),
  restoreAdvisor: (advisorId: string) => request<void>('POST', `/trash/advisors/${id(advisorId)}/restore`),
}
