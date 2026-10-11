import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import middleware, { CLIENT_IP_HEADER, PROXY_SECRET_HEADER } from './middleware.ts'

// Test değeri (gerçek anahtar değil)
const secret = 'x'.repeat(48)

/** Vercel'in ara koddan dönen yanıtı nasıl yorumladığı: hedef adres ve API'ye gidecek istek başlıkları. */
function forwarded(response: Response) {
  const names = response.headers.get('x-middleware-override-headers')?.split(',') ?? []
  const headers = new Map(names.map((name) => [name, response.headers.get(`x-middleware-request-${name}`)]))
  return { destination: response.headers.get('x-middleware-rewrite'), headers }
}

describe('Vercel ara kodu (/api → Render)', () => {
  beforeEach(() => {
    vi.stubEnv('API_ORIGIN', 'https://api.example.onrender.com')
    vi.stubEnv('API_PROXY_SECRET', secret)
  })

  afterEach(() => {
    vi.unstubAllEnvs()
  })

  it('isteği yolu ve sorgusuyla API adresine iletir, gizli anahtarı ve istemci IP\'sini ekler', () => {
    const request = new Request('https://danisman.vercel.app/api/v1/students?page=2&search=ali', {
      headers: { host: 'danisman.vercel.app', 'x-real-ip': '203.0.113.7', cookie: 'refresh_token=abc' },
    })

    const result = forwarded(middleware(request))

    expect(result.destination).toBe('https://api.example.onrender.com/api/v1/students?page=2&search=ali')
    expect(result.headers.get(PROXY_SECRET_HEADER)).toBe(secret)
    expect(result.headers.get(CLIENT_IP_HEADER)).toBe('203.0.113.7')
    expect(result.headers.get('cookie')).toBe('refresh_token=abc')
    // Host hedef adresten belirlenir; Vercel adresi Render'a gönderilmez
    expect(result.headers.has('host')).toBe(false)
  })

  it('istemcinin gönderdiği sahte gizli anahtar ve IP başlıklarını ezer', () => {
    const request = new Request('https://danisman.vercel.app/api/v1/auth/login', {
      method: 'POST',
      headers: { 'x-real-ip': '203.0.113.7', [PROXY_SECRET_HEADER]: 'sahte', [CLIENT_IP_HEADER]: '10.0.0.1' },
    })

    const result = forwarded(middleware(request))

    expect(result.headers.get(PROXY_SECRET_HEADER)).toBe(secret)
    expect(result.headers.get(CLIENT_IP_HEADER)).toBe('203.0.113.7')
  })

  it('Vercel IP bilgisi yoksa istemcinin yazdığı IP başlığını iletmez', () => {
    const request = new Request('https://danisman.vercel.app/api/v1/faculties', {
      headers: { [CLIENT_IP_HEADER]: '10.0.0.1' },
    })

    const result = forwarded(middleware(request))

    expect(result.headers.has(CLIENT_IP_HEADER)).toBe(false)
  })

  it.each([
    ['API adresi yok', undefined, secret],
    ['gizli anahtar yok', 'https://api.example.onrender.com', undefined],
    ['API adresi https değil', 'http://api.example.onrender.com', secret],
    ['API adresi geçersiz', 'api.example.onrender.com', secret],
  ])('ayar eksik veya hatalıysa (%s) isteği iletmez, 503 döner', async (_, origin, key) => {
    vi.stubEnv('API_ORIGIN', origin)
    vi.stubEnv('API_PROXY_SECRET', key)

    const response = middleware(new Request('https://danisman.vercel.app/api/v1/faculties'))

    expect(response.status).toBe(503)
    expect(response.headers.get('x-middleware-rewrite')).toBeNull()
    expect(((await response.json()) as { code: string }).code).toBe('proxy.not_configured')
  })
})
