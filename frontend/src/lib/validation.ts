import { z } from 'zod'
import { addYears, todayIso } from './format'

/**
 * Form doğrulama kuralları. Backend'deki kuralların (FluentValidation) aynısıdır; kullanıcı hatayı formu
 * göndermeden görür. Asıl kontrol her zaman backend'dedir, buradaki kurallar yalnızca kolaylık içindir.
 */

/** TC kimlik no: 11 hane, ilk hane 0 olamaz, son iki hane kontrol hanesidir. */
export function isValidNationalId(value: string): boolean {
  if (!/^[1-9]\d{10}$/.test(value)) return false
  const digits = [...value].map(Number)
  let oddSum = 0
  let evenSum = 0
  for (let i = 0; i < 9; i++) {
    if (i % 2 === 0) oddSum += digits[i]
    else evenSum += digits[i]
  }
  const tenth = (((oddSum * 7 - evenSum) % 10) + 10) % 10
  const eleventh = (oddSum + evenSum + tenth) % 10
  return digits[9] === tenth && digits[10] === eleventh
}

/**
 * Telefonu E.164 biçimine çevirir ("0532 123 45 67" → "+905321234567"); geçersizse null.
 * Backend'deki PhoneNumber.TryNormalize ile aynı kurallar: Türkiye numaraları 10 hane ve 2-5 ile başlar,
 * + ile başlayan yabancı numaralar 8-15 hane olabilir.
 */
export function normalizePhone(input: string | null | undefined): string | null {
  const trimmed = input?.trim() ?? ''
  if (!trimmed || !/^[\d\s\-().+]+$/.test(trimmed) || trimmed.lastIndexOf('+') > 0) return null

  const digits = trimmed.replace(/\D/g, '')
  const turkish = (national: string) => (national.length === 10 && /^[2-5]/.test(national) ? `+90${national}` : null)

  if (trimmed.startsWith('+')) {
    if (digits.startsWith('90')) return turkish(digits.slice(2))
    return digits.length >= 8 && digits.length <= 15 ? `+${digits}` : null
  }
  if (digits.length === 12 && digits.startsWith('90')) return turkish(digits.slice(2))
  if (digits.length === 11 && digits.startsWith('0')) return turkish(digits.slice(1))
  if (digits.length === 10) return turkish(digits)
  return null
}

const PERSON_NAME = /^\p{L}[\p{L}\p{M} '\-.]*$/u
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export const PASSWORD_MIN_LENGTH = 10
export const passwordHint = `En az ${PASSWORD_MIN_LENGTH} karakter; büyük harf, küçük harf ve rakam içermeli.`

export const rules = {
  required: (label: string) => z.string().trim().min(1, `${label} zorunludur.`),

  optionalText: (label: string, max: number) => z.string().trim().max(max, `${label} en fazla ${max} karakter olabilir.`),

  text: (label: string, max: number) =>
    z.string().trim().min(1, `${label} zorunludur.`).max(max, `${label} en fazla ${max} karakter olabilir.`),

  personName: (label: string, max = 100) =>
    z
      .string()
      .trim()
      .min(1, `${label} zorunludur.`)
      .max(max, `${label} en fazla ${max} karakter olabilir.`)
      .regex(PERSON_NAME, `${label} yalnızca harf, boşluk, kesme işareti (') ve tire (-) içerebilir.`),

  email: (label = 'E-posta') =>
    z
      .string()
      .trim()
      .min(1, `${label} zorunludur.`)
      .max(256, `${label} en fazla 256 karakter olabilir.`)
      .regex(EMAIL, 'Geçerli bir e-posta adresi girin.'),

  optionalEmail: (label = 'E-posta') =>
    z
      .string()
      .trim()
      .max(256, `${label} en fazla 256 karakter olabilir.`)
      .refine((value) => value === '' || EMAIL.test(value), 'Geçerli bir e-posta adresi girin.'),

  phone: (label = 'Telefon') =>
    z
      .string()
      .trim()
      .min(1, `${label} zorunludur.`)
      .refine((value) => normalizePhone(value) !== null, `${label} geçerli değil (ör. 0532 123 45 67).`),

  optionalPhone: (label = 'Telefon') =>
    z
      .string()
      .trim()
      .refine((value) => value === '' || normalizePhone(value) !== null, `${label} geçerli değil (ör. 0532 123 45 67).`),

  nationalId: () =>
    z
      .string()
      .trim()
      .min(1, 'TC kimlik no zorunludur.')
      .refine(isValidNationalId, 'Geçerli bir TC kimlik numarası girin (11 hane).'),

  /** Yeni şifre (Identity kuralları): en az 10 karakter, büyük/küçük harf ve rakam. */
  newPassword: () =>
    z
      .string()
      .min(PASSWORD_MIN_LENGTH, `Şifre en az ${PASSWORD_MIN_LENGTH} karakter olmalı.`)
      .max(128, 'Şifre en fazla 128 karakter olabilir.')
      .regex(/\p{Lu}/u, 'Şifre en az bir büyük harf içermeli.')
      .regex(/\p{Ll}/u, 'Şifre en az bir küçük harf içermeli.')
      .regex(/\p{Nd}/u, 'Şifre en az bir rakam içermeli.'),

  /** Seçim kutuları: boş seçim kabul edilmez. */
  choice: (label: string) => z.string().min(1, `${label} seçin.`),

  optionalPostalCode: () =>
    z
      .string()
      .trim()
      .refine((value) => value === '' || /^\d{5}$/.test(value), 'Posta kodu 5 haneli olmalı.'),

  birthDate: () =>
    z
      .string()
      .min(1, 'Doğum tarihi zorunludur.')
      .refine((value) => {
        const today = todayIso()
        return value <= addYears(today, -15) && value >= addYears(today, -100)
      }, 'Doğum tarihi geçersiz (yaş 15-100 arasında olmalı).'),

  enrollmentDate: () =>
    z
      .string()
      .min(1, 'Kayıt tarihi zorunludur.')
      .refine((value) => value >= '1950-01-01' && value <= addYears(todayIso(), 1), 'Kayıt tarihi geçersiz.'),
}

/** "Şifre (tekrar)" alanı için: iki alan eşleşmeli. */
export function withPasswordConfirmation<S extends z.ZodType<{ newPassword: string; confirmPassword: string }>>(schema: S) {
  return schema.refine((values) => values.newPassword === values.confirmPassword, {
    message: 'Şifreler eşleşmiyor.',
    path: ['confirmPassword'],
  })
}

/** Boş metni null'a çevirir (isteğe bağlı alanlar API'ye null gönderilir). */
export const emptyToNull = (value: string | null | undefined) => {
  const trimmed = value?.trim() ?? ''
  return trimmed === '' ? null : trimmed
}
