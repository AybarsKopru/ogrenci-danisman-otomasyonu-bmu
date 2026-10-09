import { z } from 'zod'
import type {
  ContactInfoDto,
  ContactInfoInput,
  Gender,
  GuardianRelationship,
  PersonalInfoDto,
  PersonalInfoInput,
  SchoolInfoDto,
  SchoolInfoInput,
} from '../../../api/types.gen'
import { formatPhone } from '../../../lib/format'
import { emptyToNull, rules } from '../../../lib/validation'

/**
 * Öğrenci formlarının ortak bölümleri: kimlik, okul, iletişim + veliler. Kayıt formu, Öğrenci İşleri'nin
 * ekleme/düzenleme formu ve öğrencinin kendi güncellemesi aynı kuralları kullanır (backend ile aynı).
 */

export const MAX_GUARDIANS = 4

export const personalSchema = z.object({
  firstName: rules.personName('Ad'),
  lastName: rules.personName('Soyad'),
  nationalId: rules.nationalId(),
  birthDate: rules.birthDate(),
  birthPlace: rules.optionalText('Doğum yeri', 100),
  gender: rules.choice('Cinsiyet'),
  nationality: z
    .string()
    .trim()
    .regex(/^[A-Za-z]{2}$/, 'Uyruk iki harfli ülke kodu olmalı (ör. TR).'),
})

export const schoolSchema = z.object({
  studentNumber: z
    .string()
    .trim()
    .regex(/^[0-9A-Za-z]{4,20}$/, 'Öğrenci no 4-20 karakter olmalı ve yalnızca harf ve rakam içermeli.'),
  facultyId: rules.choice('Fakülte'),
  departmentId: rules.choice('Bölüm'),
  classYear: rules.choice('Sınıf'),
  enrollmentDate: rules.enrollmentDate(),
})

export const guardianSchema = z.object({
  relationship: rules.choice('Yakınlık'),
  fullName: rules.personName('Ad soyad', 200),
  phone: rules.phone('Telefon'),
  email: rules.optionalEmail('E-posta'),
  isEmergencyContact: z.boolean(),
})

export const contactSchema = z.object({
  phone: rules.phone('Cep telefonu'),
  address: z.object({
    city: rules.optionalText('İl', 100),
    district: rules.optionalText('İlçe', 100),
    addressLine: rules.optionalText('Açık adres', 500),
    postalCode: rules.optionalPostalCode(),
  }),
  guardians: z
    .array(guardianSchema)
    .min(1, 'En az bir veli / yakın bilgisi girin.')
    .max(MAX_GUARDIANS, `En fazla ${MAX_GUARDIANS} veli / yakın eklenebilir.`),
})

export type PersonalValues = z.infer<typeof personalSchema>
export type SchoolValues = z.infer<typeof schoolSchema>
export type GuardianValues = z.infer<typeof guardianSchema>
export type ContactValues = z.infer<typeof contactSchema>

/** Bölüm bileşenlerinin beklediği form şekli (form bu alanların bir kısmını veya tamamını içerir). */
export interface StudentSections {
  personal: PersonalValues
  school: SchoolValues
  contact: ContactValues
}

// ------------------------------------------------------------------
// Boş form değerleri
// ------------------------------------------------------------------

export const emptyPersonal = (): PersonalValues => ({
  firstName: '',
  lastName: '',
  nationalId: '',
  birthDate: '',
  birthPlace: '',
  gender: '',
  nationality: 'TR',
})

export const emptySchool = (): SchoolValues => ({
  studentNumber: '',
  facultyId: '',
  departmentId: '',
  classYear: '',
  enrollmentDate: '',
})

export const emptyGuardian = (isEmergencyContact = false): GuardianValues => ({
  relationship: '',
  fullName: '',
  phone: '',
  email: '',
  isEmergencyContact,
})

export const emptyContact = (): ContactValues => ({
  phone: '',
  address: { city: '', district: '', addressLine: '', postalCode: '' },
  guardians: [emptyGuardian(true)],
})

// ------------------------------------------------------------------
// API yanıtı → form değerleri
// ------------------------------------------------------------------

const phoneForEdit = (value: string | null) => (value ? formatPhone(value) : '')

export const personalValuesFrom = (dto: PersonalInfoDto): PersonalValues => ({
  firstName: dto.firstName,
  lastName: dto.lastName,
  nationalId: dto.nationalIdMasked ? '' : dto.nationalId,
  birthDate: dto.birthDate,
  birthPlace: dto.birthPlace ?? '',
  gender: dto.gender,
  nationality: dto.nationality,
})

export const schoolValuesFrom = (dto: SchoolInfoDto): SchoolValues => ({
  studentNumber: dto.studentNumber,
  facultyId: dto.department.facultyId,
  departmentId: dto.department.id,
  classYear: String(dto.classYear),
  enrollmentDate: dto.enrollmentDate,
})

export const contactValuesFrom = (dto: ContactInfoDto): ContactValues => ({
  phone: phoneForEdit(dto.phone),
  address: {
    city: dto.address.city ?? '',
    district: dto.address.district ?? '',
    addressLine: dto.address.addressLine ?? '',
    postalCode: dto.address.postalCode ?? '',
  },
  guardians:
    dto.guardians.length > 0
      ? dto.guardians.map((guardian) => ({
          relationship: guardian.relationship,
          fullName: guardian.fullName,
          phone: phoneForEdit(guardian.phone),
          email: guardian.email ?? '',
          isEmergencyContact: guardian.isEmergencyContact,
        }))
      : [emptyGuardian(true)],
})

// ------------------------------------------------------------------
// Form değerleri → API isteği
// ------------------------------------------------------------------

export const toPersonalInput = (values: PersonalValues): PersonalInfoInput => ({
  firstName: values.firstName.trim(),
  lastName: values.lastName.trim(),
  nationalId: values.nationalId.trim(),
  birthDate: values.birthDate,
  birthPlace: emptyToNull(values.birthPlace),
  gender: values.gender as Gender,
  nationality: values.nationality.trim().toUpperCase(),
})

export const toSchoolInput = (values: SchoolValues): SchoolInfoInput => ({
  studentNumber: values.studentNumber.trim(),
  departmentId: values.departmentId,
  classYear: Number(values.classYear),
  enrollmentDate: values.enrollmentDate,
})

export const toContactInput = (values: ContactValues): ContactInfoInput => ({
  phone: values.phone.trim(),
  address: {
    city: emptyToNull(values.address.city),
    district: emptyToNull(values.address.district),
    addressLine: emptyToNull(values.address.addressLine),
    postalCode: emptyToNull(values.address.postalCode),
  },
  guardians: values.guardians.map((guardian) => ({
    relationship: guardian.relationship as GuardianRelationship,
    fullName: guardian.fullName.trim(),
    phone: guardian.phone.trim(),
    email: emptyToNull(guardian.email),
    isEmergencyContact: guardian.isEmergencyContact,
  })),
})
