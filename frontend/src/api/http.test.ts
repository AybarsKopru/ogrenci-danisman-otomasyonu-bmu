import { describe, expect, it, vi } from 'vitest'
import { json, mockApi, problem } from '../test/mockApi'
import { authResponse, testUsers } from '../test/renderApp'
import { studentsApi } from './endpoints'
import { ApiError, fileNameFrom, refreshSession, request, session } from './http'

describe('API istemcisi', () => {
  it('access token süresi dolunca (401) oturumu bir kez yeniler ve isteği yeni token ile tekrarlar', async () => {
    session.apply(authResponse(testUsers.official))
    const refreshed = { ...authResponse(testUsers.official), accessToken: 'yeni-token' }
    const api = mockApi({
      'POST /api/v1/auth/refresh': json(200, refreshed),
      'GET /api/v1/students': (call) =>
        call.headers.get('Authorization') === 'Bearer yeni-token'
          ? json(200, { items: [], page: 1, pageSize: 20, totalCount: 0 })
          : problem(401, 'auth.unauthenticated', 'Giriş yapmanız gerekiyor.'),
    })

    const result = await studentsApi.list({ page: 1 })

    expect(result.totalCount).toBe(0)
    expect(api.callsTo('POST', '/api/v1/auth/refresh')).toHaveLength(1)
    expect(api.callsTo('GET', '/api/v1/students')).toHaveLength(2)
    expect(session.accessToken).toBe('yeni-token')
  })

  it('aynı anda gelen 401 yanıtlarında tek bir yenileme isteği gönderir (refresh token tek kullanımlık)', async () => {
    session.apply(authResponse(testUsers.official))
    let valid = false
    const api = mockApi({
      'POST /api/v1/auth/refresh': async () => {
        await new Promise((resolve) => setTimeout(resolve, 10))
        valid = true
        return json(200, { ...authResponse(testUsers.official), accessToken: 'yeni-token' })
      },
      'GET /api/v1/advisors': () => (valid ? json(200, { items: [], page: 1, pageSize: 20, totalCount: 0 }) : problem(401, 'auth.unauthenticated', '')),
    })

    await Promise.all([request('GET', '/advisors'), request('GET', '/advisors'), request('GET', '/advisors')])

    expect(api.callsTo('POST', '/api/v1/auth/refresh')).toHaveLength(1)
  })

  it('oturum yenilenemezse oturumu kapatır ve dinleyicilere haber verir', async () => {
    session.apply(authResponse(testUsers.advisor))
    const expired = vi.fn()
    const off = session.onExpired(expired)
    mockApi({
      'POST /api/v1/auth/refresh': problem(401, 'auth.session_expired', 'Oturumunuz sona erdi.'),
      'GET /api/v1/students': problem(401, 'auth.unauthenticated', 'Giriş yapmanız gerekiyor.'),
    })

    await expect(studentsApi.list({})).rejects.toBeInstanceOf(ApiError)

    expect(expired).toHaveBeenCalledOnce()
    expect(session.accessToken).toBeNull()
    off()
  })

  it('kullanılmayan yanıt gövdelerini okur (tarayıcı isteği açık tutmasın)', async () => {
    session.apply(authResponse(testUsers.official))
    const responses: Response[] = []
    const keep = (response: Response) => (responses.push(response), response)
    mockApi({
      'POST /api/v1/auth/refresh': () => keep(json(200, { ...authResponse(testUsers.official), accessToken: 'yeni-token' })),
      'GET /api/v1/students': (call) =>
        keep(
          call.headers.get('Authorization') === 'Bearer yeni-token'
            ? json(200, { items: [], page: 1, pageSize: 20, totalCount: 0 })
            : problem(401, 'auth.unauthenticated', ''),
        ),
    })
    await studentsApi.list({})

    mockApi({ 'POST /api/v1/auth/refresh': () => keep(problem(401, 'auth.session_expired', '')) })
    await expect(refreshSession()).resolves.toBeNull()

    expect(responses).toHaveLength(4)
    expect(responses.every((response) => response.bodyUsed)).toBe(true)
  })

  it('giriş gibi oturumsuz uç noktalarda 401 için yenileme denemez', async () => {
    const api = mockApi({ 'POST /api/v1/auth/login': problem(401, 'auth.invalid_credentials', 'E-posta veya şifre hatalı.') })

    await expect(request('POST', '/auth/login', { body: {}, anonymous: true })).rejects.toMatchObject({ code: 'auth.invalid_credentials' })
    expect(api.callsTo('POST', '/api/v1/auth/refresh')).toHaveLength(0)
  })

  it('hata yanıtını (Problem Details) kod, alan hataları ve destek koduyla okur', async () => {
    mockApi({
      'POST /api/v1/registrations': problem(400, 'request.invalid', 'Lütfen işaretli alanları düzeltin.', {
        'personal.nationalId': ['TC kimlik no geçerli değil.'],
      }),
    })

    const error = await request('POST', '/registrations', { body: {}, anonymous: true }).catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({
      status: 400,
      code: 'request.invalid',
      detail: 'Lütfen işaretli alanları düzeltin.',
      traceId: 'test-trace-id',
      fieldErrors: { 'personal.nationalId': ['TC kimlik no geçerli değil.'] },
    })
  })

  it('hız sınırı aşılınca (429) bekleme süresini mesajda söyler', async () => {
    mockApi({ 'POST /api/v1/auth/login': new Response(null, { status: 429, headers: { 'Retry-After': '42' } }) })

    await expect(request('POST', '/auth/login', { body: {}, anonymous: true })).rejects.toMatchObject({
      status: 429,
      retryAfterSeconds: 42,
      detail: 'Çok fazla istek gönderildi. Lütfen 42 saniye sonra tekrar deneyin.',
    })
  })

  it('sunucuya ulaşılamazsa anlaşılır bir hata verir', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))

    await expect(request('GET', '/faculties')).rejects.toMatchObject({ status: 0, code: 'network.error' })
  })

  it('indirilen dosyanın adını Content-Disposition başlığından okur', () => {
    expect(fileNameFrom(`attachment; filename=ogrenciler.xlsx; filename*=UTF-8''%C3%B6%C4%9Frenciler-2026.xlsx`)).toBe('öğrenciler-2026.xlsx')
    expect(fileNameFrom('attachment; filename="liste.pdf"')).toBe('liste.pdf')
    expect(fileNameFrom(null)).toBeNull()
  })
})
