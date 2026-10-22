// Bu dosya otomatik üretilir, elle değiştirmeyin.
// Kaynak: src/api/openapi.json (backend API sözleşmesi) → npm run api:types

export const AcademicStatusValues = ['Active', 'Frozen', 'Graduated', 'Withdrawn'] as const
export type AcademicStatus = (typeof AcademicStatusValues)[number]

export const AcademicTitleValues = ['Professor', 'AssociateProfessor', 'AssistantProfessor', 'LecturerPhd', 'Lecturer', 'ResearchAssistantPhd', 'ResearchAssistant'] as const
export type AcademicTitle = (typeof AcademicTitleValues)[number]

export interface AcceptInvitationRequest {
  userId: string
  token: string
  newPassword: string
}

export interface AddressDto {
  city: null | string
  district: null | string
  addressLine: null | string
  postalCode: null | string
}

export interface AddressInput {
  city: null | string
  district: null | string
  addressLine: null | string
  postalCode: null | string
}

export interface AdvisorContactDto {
  fullName: string
  title: AcademicTitle
  email: string
  officePhone: null | string
  officeLocation: null | string
  officeHours: null | string
  department: DepartmentRef
}

export interface AdvisorDetailDto {
  id: string
  userId: string
  fullName: string
  title: AcademicTitle
  firstName: string
  lastName: string
  email: string
  department: DepartmentRef
  officePhone: null | string
  officeLocation: null | string
  officeHours: null | string
  activeStudentCount: number
  isActive: boolean
  version: number
}

export interface AdvisorListItemDto {
  id: string
  fullName: string
  title: AcademicTitle
  firstName: string
  lastName: string
  email: string
  department: DepartmentRef
  activeStudentCount: number
  isActive: boolean
}

export interface AdvisorLoadDto {
  advisorId: string
  fullName: string
  departmentName: string
  activeStudents: number
}

export interface AdvisorRef {
  id: string
  fullName: string
  email: string
}

export interface AdvisorStatisticsDto {
  total: number
  withoutStudents: number
  averageLoad: number
  maxLoad: number
  highestLoads: AdvisorLoadDto[]
}

export interface ApproveStudentRequest {
  advisorId: null | string
  version: number
}

export interface AssignAdvisorRequest {
  advisorId: string
  reason: null | string
}

export interface AssignmentHistoryItemDto {
  id: string
  advisor: AdvisorRef
  startedAt: string
  endedAt: null | string
  reason: null | string
  assignedByUserId: string
  assignedByName: string
}

export const AuditCategoryValues = ['DataChange', 'Security', 'DataAccess'] as const
export type AuditCategory = (typeof AuditCategoryValues)[number]

export interface AuditChangeDto {
  field: string
  label: string
  oldValue: null | string
  newValue: null | string
}

export interface AuditLogDto {
  id: number
  timestamp: string
  category: AuditCategory
  action: string
  tableName: string
  recordId: string
  userId: null | string
  userName: null | string
  userEmail: null | string
  subjectStudentId: null | string
  ipAddress: null | string
  traceId: null | string
  oldValues: null | JsonElement
  newValues: null | JsonElement
  recordLabel: null | string
  changes: AuditChangeDto[]
}

export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  user: UserInfo
}

export interface CancelImportRequest {
  version: number
}

export interface ChangeAcademicStatusRequest {
  status: AcademicStatus
  version: number
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
}

export interface CommitImportRequest {
  version: number
}

export interface ConfirmEmailRequest {
  userId: string
  token: string
}

export interface ContactInfoDto {
  phone: null | string
  address: AddressDto
  guardians: GuardianDto[]
  isComplete: boolean
}

export interface ContactInfoInput {
  phone: string
  address: AddressInput
  guardians: GuardianInput[]
}

export interface CreateAdvisorRequest {
  email: string
  title: AcademicTitle
  firstName: string
  lastName: string
  departmentId: string
  officePhone: null | string
  officeLocation: null | string
  officeHours: null | string
}

export interface CreateDepartmentRequest {
  facultyId: string
  name: string
  code: string
}

export interface CreateFacultyRequest {
  name: string
}

export interface CreateNoteRequest {
  type: NoteType
  meetingDate: null | string
  subject: string
  content: string
}

export interface CreateStaffUserRequest {
  email: string
  fullName: string
  role: string
}

export interface CreateStudentRequest {
  email: string
  personal: PersonalInfoInput
  school: SchoolInfoInput
  contact: ContactInfoInput
}

export interface DashboardDto {
  users: UserStatistics
  students: StudentStatisticsDto
  advisors: AdvisorStatisticsDto
  departments: DepartmentLoadDto[]
  recentAssignments: RecentAssignmentDto[]
  lastImport: null | LastImportDto
  security: SecurityStatisticsDto
  generatedAt: string
}

export interface DepartmentDto {
  id: string
  name: string
  code: string
  isActive: boolean
}

export interface DepartmentLoadDto {
  departmentId: string
  departmentName: string
  facultyName: string
  activeStudents: number
  advisors: number
}

export interface DepartmentRef {
  id: string
  name: string
  code: string
  facultyId: string
  facultyName: string
}

export interface EntityTagHeaderValue {
  tag?: StringSegment
  isWeak?: boolean
}

export const ExportFormatValues = ['Xlsx', 'Pdf'] as const
export type ExportFormat = (typeof ExportFormatValues)[number]

export interface FacultyDto {
  id: string
  name: string
  isActive: boolean
  departments: DepartmentDto[]
}

export interface FileContentResult {
  fileContents?: string
  contentType?: null | string
  fileDownloadName?: null | string
  lastModified?: null | string
  entityTag?: null | EntityTagHeaderValue
  enableRangeProcessing?: boolean
}

export interface ForgotPasswordRequest {
  email: string
}

export const GenderValues = ['Female', 'Male'] as const
export type Gender = (typeof GenderValues)[number]

export interface GuardianDto {
  id: string
  relationship: GuardianRelationship
  fullName: string
  phone: string
  email: null | string
  isEmergencyContact: boolean
}

export interface GuardianInput {
  relationship: GuardianRelationship
  fullName: string
  phone: string
  email: null | string
  isEmergencyContact: boolean
}

export const GuardianRelationshipValues = ['Mother', 'Father', 'LegalGuardian', 'Sibling', 'Spouse', 'Relative', 'Other'] as const
export type GuardianRelationship = (typeof GuardianRelationshipValues)[number]

export interface ImportCountsDto {
  total: number
  create: number
  update: number
  unchanged: number
  pendingRegistration: number
  conflict: number
  invalid: number
  ignored: number
  applied: number
  failed: number
}

export interface ImportDto {
  id: string
  source: string
  status: ImportStatus
  requestedBy: string
  requestedAt: string
  readyAt: null | string
  expiresAt: null | string
  commitRequestedBy: null | string
  commitRequestedAt: null | string
  completedAt: null | string
  failureReason: null | string
  totalRows: number
  processedRows: number
  counts: ImportCountsDto
  version: number
}

export const ImportRowActionValues = ['Create', 'Update', 'Unchanged', 'PendingRegistration', 'Conflict', 'Invalid', 'Ignored'] as const
export type ImportRowAction = (typeof ImportRowActionValues)[number]

export interface ImportRowDto {
  rowNumber: number
  studentNumber: string
  fullName: string
  action: ImportRowAction
  outcome: ImportRowOutcome
  messages: string[]
  studentId: null | string
}

export const ImportRowOutcomeValues = ['NotApplied', 'Applied', 'Skipped', 'Failed'] as const
export type ImportRowOutcome = (typeof ImportRowOutcomeValues)[number]

export const ImportStatusValues = ['Pending', 'Ready', 'Committing', 'Completed', 'Failed', 'Cancelled', 'Expired'] as const
export type ImportStatus = (typeof ImportStatusValues)[number]

export type JsonElement = unknown

export interface LastImportDto {
  id: string
  status: ImportStatus
  requestedAt: string
  completedAt: null | string
  totalRows: number
}

export interface LoginRequest {
  email: string
  password: string
}

export interface MoveToTrashRequest {
  reason: string
  version: number
}

export interface NoteAuthorDto {
  advisorId: string
  fullName: string
}

export interface NoteDto {
  id: string
  type: NoteType
  meetingDate: null | string
  subject: string
  content: string
  author: NoteAuthorDto
  canEdit: boolean
  createdAt: string
  updatedAt: string
  version: number
}

export const NoteTypeValues = ['Meeting', 'OnlineMeeting', 'PhoneCall', 'Email', 'General'] as const
export type NoteType = (typeof NoteTypeValues)[number]

export interface PagedResultOfAdvisorListItemDto {
  items: AdvisorListItemDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PagedResultOfAuditLogDto {
  items: AuditLogDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PagedResultOfImportDto {
  items: ImportDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PagedResultOfImportRowDto {
  items: ImportRowDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PagedResultOfNoteDto {
  items: NoteDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PagedResultOfStudentListItemDto {
  items: StudentListItemDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PagedResultOfTrashItemDto {
  items: TrashItemDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PagedResultOfUserListItemDto {
  items: UserListItemDto[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}

export interface PersonalInfoDto {
  firstName: string
  lastName: string
  nationalId: string
  nationalIdMasked: boolean
  birthDate: string
  birthPlace: null | string
  gender: Gender
  nationality: string
}

export interface PersonalInfoInput {
  firstName: string
  lastName: string
  nationalId: string
  birthDate: string
  birthPlace: null | string
  gender: Gender
  nationality: string
}

export interface PrivacyNoticeDto {
  version: string
  title: string
  content: string
}

export interface ProblemDetails {
  type?: null | string
  title?: null | string
  status?: null | number
  detail?: null | string
  instance?: null | string
}

export interface RecentAssignmentDto {
  studentId: string
  studentName: string
  studentNumber: string
  isTransfer: boolean
  fromAdvisor: null | string
  toAdvisor: string
  reason: null | string
  assignedBy: string
  at: string
}

export interface RegisterStudentRequest {
  email: string
  password: string
  personal: PersonalInfoInput
  school: SchoolInfoInput
  contact: ContactInfoInput
  kvkkConsent: boolean
  kvkkConsentVersion: string
}

export interface RegistrationInfoDto {
  status: RegistrationStatus
  submittedAt: string
  reviewedAt: null | string
  rejectionReason: null | string
  kvkkConsentVersion: null | string
  kvkkConsentedAt: null | string
}

export interface RegistrationResponse {
  studentId: string
  message: string
}

export const RegistrationStatusValues = ['PendingApproval', 'Approved', 'Rejected'] as const
export type RegistrationStatus = (typeof RegistrationStatusValues)[number]

export interface RegistryFieldComparison {
  field: string
  label: string
  studentValue: null | string
  registryValue: null | string
  matches: boolean
}

export interface RegistryMatchDto {
  found: boolean
  allMatch: boolean
  source: string
  message: null | string
  fields: RegistryFieldComparison[]
}

export interface RejectStudentRequest {
  reason: string
  version: number
}

export interface ResendConfirmationRequest {
  email: string
}

export interface ResetPasswordRequest {
  userId: string
  token: string
  newPassword: string
}

export interface ResubmitRegistrationRequest {
  version: number
}

export interface SchoolInfoDto {
  studentNumber: string
  department: DepartmentRef
  classYear: number
  enrollmentDate: string
}

export interface SchoolInfoInput {
  studentNumber: string
  departmentId: string
  classYear: number
  enrollmentDate: string
}

export interface SecurityStatisticsDto {
  failedLoginsLast24Hours: number
  lockoutsLast24Hours: number
  sessionTheftSuspectedLast7Days: number
}

export interface StringSegment {
  buffer?: null | string
  offset?: number
  length?: number
  value?: null | string
  hasValue?: boolean
}

export interface StudentDetailDto {
  id: string
  email: string
  personal: PersonalInfoDto
  school: SchoolInfoDto
  contact: ContactInfoDto
  academicStatus: AcademicStatus
  registration: RegistrationInfoDto
  currentAdvisor: null | AdvisorRef
  createdAt: string
  updatedAt: string
  version: number
}

export interface StudentListItemDto {
  id: string
  studentNumber: string
  firstName: string
  lastName: string
  email: string
  departmentName: string
  departmentCode: string
  classYear: number
  academicStatus: AcademicStatus
  registrationStatus: RegistrationStatus
  submittedAt: string
  currentAdvisor: null | AdvisorRef
}

export interface StudentStatisticsDto {
  total: number
  pendingApproval: number
  rejected: number
  approved: number
  byAcademicStatus: Record<string, number>
  withoutAdvisor: number
  incompleteContact: number
  registeredLast7Days: number
}

export interface TrashItemDto {
  id: string
  type: TrashItemType
  fullName: string
  email: string
  detail: string
  deletedAt: string
  deletedByUserId: null | string
  deletedByName: string
  reason: string
}

export const TrashItemTypeValues = ['Student', 'Advisor'] as const
export type TrashItemType = (typeof TrashItemTypeValues)[number]

export interface UpdateAdvisorRequest {
  title: AcademicTitle
  firstName: string
  lastName: string
  departmentId: string
  officePhone: null | string
  officeLocation: null | string
  officeHours: null | string
  version: number
}

export interface UpdateDepartmentRequest {
  name: string
  code: string
  isActive: boolean
}

export interface UpdateFacultyRequest {
  name: string
  isActive: boolean
}

export interface UpdateMyAdvisorProfileRequest {
  officePhone: null | string
  officeLocation: null | string
  officeHours: null | string
  version: number
}

export interface UpdateMyContactRequest {
  contact: ContactInfoInput
  version: number
}

export interface UpdateMyRegistrationRequest {
  personal: PersonalInfoInput
  school: SchoolInfoInput
  version: number
}

export interface UpdateNoteRequest {
  type: NoteType
  meetingDate: null | string
  subject: string
  content: string
  version: number
}

export interface UpdateStudentRequest {
  personal: PersonalInfoInput
  school: SchoolInfoInput
  contact: ContactInfoInput
  version: number
}

export interface UserInfo {
  id: string
  email: string
  fullName: string
  roles: string[]
  mustChangePassword: boolean
}

export interface UserListItemDto {
  id: string
  email: string
  fullName: string
  roles: string[]
  isActive: boolean
  emailConfirmed: boolean
  createdAt: string
  lastLoginAt: null | string
}

export interface UserStatistics {
  total: number
  active: number
  inactive: number
  pendingInvitation: number
  lockedOut: number
  byRole: Record<string, number>
}

export interface ValidationProblemDetails {
  type?: null | string
  title?: null | string
  status?: null | number
  detail?: null | string
  instance?: null | string
  errors?: Record<string, string[]>
}
