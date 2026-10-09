import { BASE_URL } from './support/env'

/** Test sistemi (Docker Compose) ayağa kalkana kadar bekler: web + API + veritabanı hazır olmalı. */
export default async function globalSetup() {
  const deadline = Date.now() + 180_000
  let lastError = ''
  while (Date.now() < deadline) {
    try {
      const response = await fetch(`${BASE_URL}/api/health`)
      if (response.ok) return
      lastError = `HTTP ${response.status}`
    } catch (error) {
      lastError = error instanceof Error ? error.message : String(error)
    }
    await new Promise((resolve) => setTimeout(resolve, 2_000))
  }
  throw new Error(
    `Test sistemine ulaşılamadı (${BASE_URL}): ${lastError}. Önce çalıştırın: docker compose -p ogrenci-e2e --env-file e2e/e2e.env up -d --build`,
  )
}
