import type {
  AcademicStatus,
  AcademicTitle,
  AuditCategory,
  Gender,
  GuardianRelationship,
  ImportRowAction,
  ImportRowOutcome,
  ImportStatus,
  NoteType,
  RegistrationStatus,
} from '../api/types.gen'

/** API'deki sabit değerlerin (enum) arayüzde gösterilen Türkçe karşılıkları. */

export const Roles = {
  Admin: 'Admin',
  SchoolOfficial: 'SchoolOfficial',
  Advisor: 'Advisor',
  Student: 'Student',
} as const
export type Role = (typeof Roles)[keyof typeof Roles]

export const roleLabels: Record<string, string> = {
  Admin: 'Admin',
  SchoolOfficial: 'Okul Yetkilisi',
  Advisor: 'Danışman',
  Student: 'Öğrenci',
}

export const academicStatusLabels: Record<AcademicStatus, string> = {
  Active: 'Aktif',
  Frozen: 'Kayıt dondurdu',
  Graduated: 'Mezun',
  Withdrawn: 'Ayrıldı',
}

export const registrationStatusLabels: Record<RegistrationStatus, string> = {
  PendingApproval: 'Onay bekliyor',
  Approved: 'Onaylandı',
  Rejected: 'Reddedildi',
}

export const genderLabels: Record<Gender, string> = {
  Female: 'Kadın',
  Male: 'Erkek',
}

export const guardianRelationshipLabels: Record<GuardianRelationship, string> = {
  Mother: 'Anne',
  Father: 'Baba',
  LegalGuardian: 'Vasi',
  Sibling: 'Kardeş',
  Spouse: 'Eş',
  Relative: 'Akraba',
  Other: 'Diğer',
}

export const academicTitleLabels: Record<AcademicTitle, string> = {
  Professor: 'Prof. Dr.',
  AssociateProfessor: 'Doç. Dr.',
  AssistantProfessor: 'Dr. Öğr. Üyesi',
  LecturerPhd: 'Öğr. Gör. Dr.',
  Lecturer: 'Öğr. Gör.',
  ResearchAssistantPhd: 'Arş. Gör. Dr.',
  ResearchAssistant: 'Arş. Gör.',
}

export const noteTypeLabels: Record<NoteType, string> = {
  Meeting: 'Yüz yüze görüşme',
  OnlineMeeting: 'Çevrim içi görüşme',
  PhoneCall: 'Telefon görüşmesi',
  Email: 'E-posta',
  General: 'Genel not',
}

export const importStatusLabels: Record<ImportStatus, string> = {
  Pending: 'Önizleme hazırlanıyor',
  Ready: 'Önizleme hazır',
  Committing: 'Uygulanıyor',
  Completed: 'Tamamlandı',
  Failed: 'Başarısız',
  Cancelled: 'İptal edildi',
  Expired: 'Süresi doldu',
}

export const importRowActionLabels: Record<ImportRowAction, string> = {
  Create: 'Yeni kayıt',
  Update: 'Güncellenecek',
  Unchanged: 'Değişiklik yok',
  PendingRegistration: 'Onay bekleyen kendi kaydı',
  Conflict: 'Çakışma',
  Invalid: 'Hatalı',
  Ignored: 'Yoksayıldı',
}

export const importRowOutcomeLabels: Record<ImportRowOutcome, string> = {
  NotApplied: 'Uygulanmadı',
  Applied: 'Uygulandı',
  Skipped: 'Atlandı',
  Failed: 'Başarısız',
}

export const auditCategoryLabels: Record<AuditCategory, string> = {
  DataChange: 'Veri değişikliği',
  Security: 'Güvenlik',
  DataAccess: 'Kişisel veri erişimi',
}

export const auditActionLabels: Record<string, string> = {
  Created: 'Oluşturuldu',
  Updated: 'Güncellendi',
  Deleted: 'Silindi',
  LoginSucceeded: 'Giriş yapıldı',
  LoginFailed: 'Başarısız giriş',
  LockedOut: 'Hesap kilitlendi',
  Logout: 'Çıkış yapıldı',
  PasswordChanged: 'Şifre değiştirildi',
  PasswordChangeFailed: 'Şifre değiştirme başarısız',
  PasswordResetRequested: 'Şifre sıfırlama istendi',
  PasswordReset: 'Şifre sıfırlandı',
  EmailConfirmed: 'E-posta doğrulandı',
  InvitationAccepted: 'Davet kabul edildi',
  SessionTheftSuspected: 'Oturum çalınma şüphesi',
  UnconfirmedRegistrationDeleted: 'Doğrulanmamış kayıt silindi',
  StudentViewed: 'Öğrenci bilgisi görüntülendi',
  NotesViewed: 'Notlar görüntülendi',
  StudentsExported: 'Öğrenci listesi dışa aktarıldı',
  RegistryRecordViewed: 'Okul kaydı sorgulandı',
}

/** Güvenlik olaylarındaki neden kodları (ör. başarısız girişin nedeni) */
export const auditReasonLabels: Record<string, string> = {
  unknown_email: 'Kayıtlı olmayan e-posta',
  wrong_password: 'Yanlış şifre',
  locked_out: 'Hesap kilitli',
  inactive_account: 'Hesap pasif',
  email_not_confirmed: 'E-posta doğrulanmamış',
  wrong_current_password: 'Mevcut şifre yanlış',
}

export const auditTableLabels: Record<string, string> = {
  Auth: 'Oturum',
  Users: 'Kullanıcılar',
  UserRoles: 'Kullanıcı rolleri',
  Students: 'Öğrenciler',
  StudentGuardians: 'Veliler',
  Advisors: 'Danışmanlar',
  AdvisorAssignments: 'Danışman atamaları',
  AdvisorNotes: 'Danışman notları',
  Faculties: 'Fakülteler',
  Departments: 'Bölümler',
  StudentImports: 'Okul aktarımları',
  StudentImportRows: 'Aktarım satırları',
}

export const classYearLabel = (classYear: number) => (classYear === 0 ? 'Hazırlık' : `${classYear}. sınıf`)

/** Sınıf seçenekleri: 0 = hazırlık, 1-7 */
export const classYearOptions = Array.from({ length: 8 }, (_, year) => ({ value: year, label: classYearLabel(year) }))

export const labelOf = (labels: Record<string, string>, value: string | null | undefined) =>
  value ? (labels[value] ?? value) : ''
