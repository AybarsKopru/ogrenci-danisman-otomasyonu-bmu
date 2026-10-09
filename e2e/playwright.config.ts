import { defineConfig, devices } from '@playwright/test'
import { BASE_URL } from './support/env'

/**
 * Uçtan uca testler: gerçek tarayıcı + gerçek sistem (Docker Compose ile ayrı bir test kopyası: web, API, PostgreSQL, Mailpit).
 * Testler sistemdeki veriyi değiştirdiği için sırayla çalışır (workers: 1). Çalıştırma: README "Uçtan uca testler".
 */
export default defineConfig({
  testDir: './tests',
  globalSetup: './global-setup.ts',
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: BASE_URL,
    locale: 'tr-TR',
    timezoneId: 'Europe/Istanbul',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    // İlk kurulum: Admin'in ilk girişte şifresini değiştirmesi (diğer testler yeni şifreyi kullanır)
    { name: 'kurulum', testMatch: /setup\.spec\.ts/ },
    {
      name: 'masaustu',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } },
      dependencies: ['kurulum'],
      testIgnore: [/setup\.spec\.ts/, /mobile\.spec\.ts/],
    },
    { name: 'mobil', use: { ...devices['Pixel 7'] }, dependencies: ['kurulum'], testMatch: /mobile\.spec\.ts/ },
  ],
})
