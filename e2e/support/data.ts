/** Her çalıştırmada farklı (çakışmayan) test verisi üretir. Gerçek kişilere ait değildir. */

/** Kontrol haneleri doğru, 11 haneli bir TC kimlik numarası (ilk hane 9: gerçek numaralarla karışmasın diye) */
export function nationalId(): string {
  const digits = [9, ...Array.from({ length: 8 }, () => Math.floor(Math.random() * 10))]
  let odd = 0
  let even = 0
  digits.forEach((digit, index) => (index % 2 === 0 ? (odd += digit) : (even += digit)))
  const tenth = (((odd * 7 - even) % 10) + 10) % 10
  const eleventh = (odd + even + tenth) % 10
  return [...digits, tenth, eleventh].join('')
}

/** 8 haneli benzersiz öğrenci numarası */
export function studentNumber(): string {
  return `9${String(Date.now()).slice(-7)}`
}

export function uniqueEmail(prefix: string): string {
  return `${prefix}.${Date.now().toString(36)}${Math.random().toString(36).slice(2, 5)}@e2e.local`
}
