import { readFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'

// Canlıda nginx yok: güvenlik başlıkları ve yönlendirmeler vercel.json'dan gelir.
// Yerel/Docker sistemiyle canlı sistem aynı korumaya sahip olsun diye iki dosya burada karşılaştırılır.

interface VercelConfig {
  rewrites: { source: string; destination: string }[]
  headers: { source: string; headers: { key: string; value: string }[] }[]
}

const here = dirname(fileURLToPath(import.meta.url))
const vercel = JSON.parse(readFileSync(join(here, 'vercel.json'), 'utf8')) as VercelConfig
const nginxHeaders = readFileSync(join(here, 'nginx', 'security-headers.conf'), 'utf8')

function headersFor(path: string): Map<string, string> {
  const result = new Map<string, string>()
  for (const rule of vercel.headers) {
    if (new RegExp(`^${rule.source}$`).test(path)) {
      for (const header of rule.headers) {
        result.set(header.key, header.value)
      }
    }
  }
  return result
}

describe('Vercel ayarları (vercel.json)', () => {
  it('uygulama sayfalarına nginx ile aynı güvenlik başlıklarını ekler', () => {
    const expected = new Map(
      [...nginxHeaders.matchAll(/^add_header\s+(\S+)\s+"([^"]*)"\s+always;/gm)].map((m) => [m[1], m[2]]),
    )
    expect(expected.size).toBeGreaterThan(5)

    for (const path of ['/', '/giris', '/ogrenciler/123', '/assets/index-abc.js']) {
      const actual = headersFor(path)
      for (const [name, value] of expected) {
        expect(actual.get(name), `${path} → ${name}`).toBe(value)
      }
    }
  })

  it('API yanıtlarına sayfa başlıklarını eklemez (API kendi başlıklarını gönderir)', () => {
    expect(headersFor('/api/v1/students').size).toBe(0)
  })

  it('derleme dosyalarını uzun süre, index.html\'i hiç önbelleğe almaz', () => {
    expect(headersFor('/assets/index-abc.js').get('Cache-Control')).toBe('public, max-age=31536000, immutable')
    expect(headersFor('/').get('Cache-Control')).toBe('no-cache')
    expect(headersFor('/sifre-sifirla').get('Cache-Control')).toBe('no-cache')
  })

  it('bilinmeyen sayfa yollarını React uygulamasına yönlendirir, /api ve /assets hariç', () => {
    const [spa] = vercel.rewrites
    const matches = (path: string) => new RegExp(`^${spa.source}$`).test(path)

    expect(spa.destination).toBe('/index.html')
    expect(matches('/eposta-dogrula')).toBe(true)
    expect(matches('/davet')).toBe(true)
    // API istekleri ara koda (middleware.ts) bırakılır; olmayan bir API adresi index.html ile yanıtlanmaz
    expect(matches('/api/v1/students')).toBe(false)
    expect(matches('/assets/olmayan.js')).toBe(false)
  })
})
