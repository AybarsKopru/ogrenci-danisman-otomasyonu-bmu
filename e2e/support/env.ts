/**
 * Test sisteminin adresleri ve hesapları. Varsayılanlar e2e/e2e.env ile aynıdır (yalnızca test sistemi için).
 * Başka bir sisteme karşı çalıştırmak için ortam değişkenleriyle değiştirilebilir.
 */
export const BASE_URL = process.env.E2E_BASE_URL ?? 'http://127.0.0.1:8180'
export const MAILPIT_URL = process.env.E2E_MAILPIT_URL ?? 'http://127.0.0.1:8125'

export const DEMO_PASSWORD = process.env.E2E_DEMO_PASSWORD ?? 'E2e-Demo-Sifre-2026'
export const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@e2e.local'
/** Seed ile oluşan ilk şifre (ilk girişte değiştirilmesi zorunlu) */
export const ADMIN_INITIAL_PASSWORD = process.env.E2E_ADMIN_INITIAL_PASSWORD ?? 'E2e-Admin-Ilk-2026'
/** Kurulum testinde belirlenen yeni şifre */
export const ADMIN_PASSWORD = process.env.E2E_ADMIN_PASSWORD ?? 'E2e-Admin-Yeni-2026'

export const accounts = {
  official: { email: 'yetkili@demo.local', password: DEMO_PASSWORD, name: 'Zeynep Kaya' },
  advisor1: { email: 'danisman1@demo.local', password: DEMO_PASSWORD, name: 'Ayşe Yılmaz' },
  advisor2: { email: 'danisman2@demo.local', password: DEMO_PASSWORD, name: 'Mehmet Demir' },
  student1: { email: 'ogrenci1@demo.local', password: DEMO_PASSWORD, name: 'Ali Çelik', number: '2024001' },
  student2: { email: 'ogrenci2@demo.local', password: DEMO_PASSWORD, name: 'Elif Şahin', number: '2024002' },
  student3: { email: 'ogrenci3@demo.local', password: DEMO_PASSWORD, name: 'Can Öztürk', number: '2024003' },
  admin: { email: ADMIN_EMAIL, password: ADMIN_PASSWORD, name: 'Sistem Yöneticisi' },
} as const

export type Account = { email: string; password: string }
