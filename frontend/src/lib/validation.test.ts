import { describe, expect, it } from 'vitest'
import { formatDate, formatPhone } from './format'
import { toFormPath } from './serverErrors'
import { isValidNationalId, normalizePhone, rules } from './validation'

describe('TC kimlik no (backend ile aynı algoritma)', () => {
  it.each(['10000000146', '12345678950', '99999999990'])('%s geçerli', (value) => {
    expect(isValidNationalId(value)).toBe(true)
  })

  it.each([
    ['01234567890', 'ilk hane 0'],
    ['1000000014', '10 hane'],
    ['10000000147', 'son kontrol hanesi yanlış'],
    ['10000000156', '10. hane yanlış'],
    ['1000000014a', 'harf içeriyor'],
    ['', 'boş'],
  ])('%s geçersiz (%s)', (value) => {
    expect(isValidNationalId(value)).toBe(false)
  })
})

describe('telefon normalleştirme (backend PhoneNumber.TryNormalize ile aynı)', () => {
  it.each([
    ['0532 123 45 67', '+905321234567'],
    ['532-123-4567', '+905321234567'],
    ['+90 (532) 123 45 67', '+905321234567'],
    ['905321234567', '+905321234567'],
    ['0312 555 00 11', '+903125550011'],
    ['+49 30 1234567', '+49301234567'],
  ])('%s → %s', (input, expected) => {
    expect(normalizePhone(input)).toBe(expected)
  })

  it.each(['', '123', '0632 123 45 67', '0532 123 45 6x', '+90 532 123', '0532+1234567'])('%s geçersiz', (input) => {
    expect(normalizePhone(input)).toBeNull()
  })

  it('E.164 numarayı okunur biçimde gösterir', () => {
    expect(formatPhone('+905321234567')).toBe('0532 123 45 67')
    expect(formatPhone('+49301234567')).toBe('+49301234567')
  })
})

describe('şifre kuralları', () => {
  const schema = rules.newPassword()

  it('en az 10 karakter, büyük/küçük harf ve rakam ister', () => {
    expect(schema.safeParse('Kisa1').success).toBe(false)
    expect(schema.safeParse('tumukucukharf1').success).toBe(false)
    expect(schema.safeParse('TUMUBUYUKHARF1').success).toBe(false)
    expect(schema.safeParse('RakamYokSifre').success).toBe(false)
    expect(schema.safeParse('Gecerli-Sifre-123').success).toBe(true)
  })

  it('Türkçe harfleri büyük/küçük harf sayar', () => {
    expect(schema.safeParse('ŞİFREçok123').success).toBe(true)
  })
})

describe('yardımcılar', () => {
  it('API alan yolunu form alan yoluna çevirir', () => {
    expect(toFormPath('contact.guardians[0].phone')).toBe('contact.guardians.0.phone')
    expect(toFormPath('personal.nationalId')).toBe('personal.nationalId')
  })

  it('yalnızca tarih değerini saat dilimi kaydırmadan gösterir', () => {
    expect(formatDate('2004-05-17')).toBe('17.05.2004')
  })
})
