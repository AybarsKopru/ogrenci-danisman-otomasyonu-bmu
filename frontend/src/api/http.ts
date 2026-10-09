import type { AuthResponse } from './types.gen'

/**
 * API istemcisi. Access token yalnızca bellekte tutulur (localStorage'a yazılmaz; XSS ile çalınması zorlaşır).
 * Refresh token httpOnly cookie'dedir, JavaScript göremez. Access token süresi dolunca (401) oturum bir kez
 * yenilenir ve istek tekrarlanır; yenileme de başarısız olursa kullanıcı giriş sayfasına yönlendirilir.
 */

const API_BASE = '/api/v1'
const REFRESH_LOCK = 'ogrenci-danisman-oturum-yenileme'

export type FieldErrors = Record<string, string[]>

/** Backend'in RFC 9457 hata yanıtı (Problem Details) veya ağ hatası. */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly title: string
  readonly detail?: string
  readonly traceId?: string
  readonly fieldErrors: FieldErrors
  readonly retryAfterSeconds?: number

  constructor(init: {
    status: number
    code: string
    title: string
    detail?: string
    traceId?: string
    fieldErrors?: FieldErrors
    retryAfterSeconds?: number
  }) {
    super(init.detail ?? init.title)
    this.name = 'ApiError'
    this.status = init.status
    this.code = init.code
    this.title = init.title
    this.detail = init.detail
    this.traceId = init.traceId
    this.fieldErrors = init.fieldErrors ?? {}
    this.retryAfterSeconds = init.retryAfterSeconds
  }
}

export const isApiError = (error: unknown): error is ApiError => error instanceof ApiError

/** Kullanıcıya gösterilecek hata metni. */
export function errorMessage(error: unknown) {
  if (isApiError(error)) return error.detail ?? error.title
  return 'Beklenmeyen bir hata oluştu. Sayfayı yenileyip tekrar deneyin.'
}

// ------------------------------------------------------------------
// Oturum (bellekte)
// ------------------------------------------------------------------

let accessToken: string | null = null
const refreshedListeners = new Set<(session: AuthResponse) => void>()
const expiredListeners = new Set<() => void>()

export const session = {
  get accessToken() {
    return accessToken
  },
  /** Giriş, şifre değiştirme veya davet kabulünden dönen oturumu uygular. */
  apply(response: AuthResponse) {
    accessToken = response.accessToken
    refreshedListeners.forEach((listener) => listener(response))
  },
  clear() {
    accessToken = null
  },
  onRefreshed(listener: (session: AuthResponse) => void) {
    refreshedListeners.add(listener)
    return () => refreshedListeners.delete(listener)
  },
  onExpired(listener: () => void) {
    expiredListeners.add(listener)
    return () => expiredListeners.delete(listener)
  },
}

let refreshInFlight: Promise<AuthResponse | null> | null = null

/**
 * Cookie'deki refresh token ile yeni access token alır. Refresh token tek kullanımlıktır: aynı anda iki istek
 * (iki sekme veya iki çağrı) aynı token'ı kullanırsa biri reddedilir. Bu yüzden yenileme sekme içinde tek
 * isteğe indirilir ve sekmeler arasında Web Locks ile sıraya konur; sıradaki sekme güncel cookie'yi gönderir.
 */
export function refreshSession(): Promise<AuthResponse | null> {
  refreshInFlight ??= runExclusive(async () => {
    try {
      const response = await fetch(`${API_BASE}/auth/refresh`, {
        method: 'POST',
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      })
      if (!response.ok) {
        // Gövde okunmazsa tarayıcı isteği açık tutar (bağlantı serbest kalmaz)
        await discardBody(response)
        return null
      }
      const result = (await response.json()) as AuthResponse
      session.apply(result)
      return result
    } catch {
      return null
    }
  }).finally(() => {
    refreshInFlight = null
  })
  return refreshInFlight
}

async function discardBody(response: Response) {
  try {
    // Hata gövdeleri küçüktür; okumak, iptal etmekten farklı olarak tarayıcı araçlarında isteği "iptal edildi" göstermez
    await response.text()
  } catch {
    // Gövde zaten okunmuş veya bağlantı kopmuş
  }
}

function runExclusive<T>(task: () => Promise<T>): Promise<T> {
  const locks = typeof navigator !== 'undefined' ? navigator.locks : undefined
  return locks?.request ? locks.request(REFRESH_LOCK, task) : task()
}

function expireSession() {
  accessToken = null
  expiredListeners.forEach((listener) => listener())
}

// ------------------------------------------------------------------
// İstekler
// ------------------------------------------------------------------

export type QueryValue = string | number | boolean | null | undefined
export type Query = Record<string, QueryValue>

interface RequestOptions {
  query?: Query
  body?: unknown
  signal?: AbortSignal
  /** Giriş/kayıt gibi oturum gerektirmeyen uç noktalar: 401'de oturum yenilenmez. */
  anonymous?: boolean
}

export function buildUrl(path: string, query?: Query) {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== null && value !== '') {
      params.set(key, String(value))
    }
  }
  const search = params.toString()
  return `${API_BASE}${path}${search ? `?${search}` : ''}`
}

async function send(method: string, path: string, options: RequestOptions, accept: string): Promise<Response> {
  const headers: Record<string, string> = { Accept: accept }
  if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }
  if (accessToken && !options.anonymous) {
    headers.Authorization = `Bearer ${accessToken}`
  }

  try {
    return await fetch(buildUrl(path, options.query), {
      method,
      headers,
      credentials: 'same-origin',
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    throw new ApiError({
      status: 0,
      code: 'network.error',
      title: 'Sunucuya ulaşılamıyor.',
      detail: 'Sunucuya ulaşılamıyor. İnternet bağlantınızı kontrol edip tekrar deneyin.',
    })
  }
}

/** 401 gelirse oturumu bir kez yenileyip isteği tekrarlar. */
async function sendWithSession(method: string, path: string, options: RequestOptions, accept: string) {
  let response = await send(method, path, options, accept)
  if (response.status === 401 && !options.anonymous) {
    const refreshed = await refreshSession()
    if (!refreshed) {
      expireSession()
      throw await toApiError(response)
    }
    await discardBody(response)
    response = await send(method, path, options, accept)
    if (response.status === 401) {
      expireSession()
    }
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response
}

export async function request<T>(method: string, path: string, options: RequestOptions = {}): Promise<T> {
  const response = await sendWithSession(method, path, options, 'application/json')
  if (response.status === 204 || response.headers.get('Content-Length') === '0') {
    return undefined as T
  }
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

export interface DownloadedFile {
  blob: Blob
  fileName: string
}

/** Dosya indirme (Excel/PDF). Dosya adı Content-Disposition başlığından okunur. */
export async function download(path: string, query: Query, fallbackName: string): Promise<DownloadedFile> {
  const response = await sendWithSession('GET', path, { query }, '*/*')
  return { blob: await response.blob(), fileName: fileNameFrom(response.headers.get('Content-Disposition')) ?? fallbackName }
}

export function fileNameFrom(contentDisposition: string | null): string | null {
  if (!contentDisposition) return null
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(contentDisposition)
  if (encoded) {
    try {
      return decodeURIComponent(encoded[1].replace(/"/g, ''))
    } catch {
      // aşağıdaki düz ada düş
    }
  }
  const plain = /filename="?([^";]+)"?/i.exec(contentDisposition)
  return plain ? plain[1] : null
}

export async function toApiError(response: Response): Promise<ApiError> {
  const retryAfter = Number(response.headers.get('Retry-After'))
  const retryAfterSeconds = Number.isFinite(retryAfter) && retryAfter > 0 ? retryAfter : undefined

  let problem: Record<string, unknown> = {}
  try {
    const text = await response.text()
    problem = text ? (JSON.parse(text) as Record<string, unknown>) : {}
  } catch {
    // gövde JSON değil (ör. proxy hatası); aşağıdaki varsayılanlar kullanılır
  }

  const text = (value: unknown) => (typeof value === 'string' && value.length > 0 ? value : undefined)
  const status = response.status
  return new ApiError({
    status,
    code: text(problem.code) ?? defaultCode(status),
    title: text(problem.title) ?? defaultTitle(status),
    detail: text(problem.detail) ?? (status === 429 ? rateLimitMessage(retryAfterSeconds) : undefined),
    traceId: text(problem.traceId) ?? response.headers.get('X-Request-Id') ?? undefined,
    fieldErrors: isFieldErrors(problem.errors) ? problem.errors : undefined,
    retryAfterSeconds,
  })
}

function isFieldErrors(value: unknown): value is FieldErrors {
  return typeof value === 'object' && value !== null && Object.values(value).every(Array.isArray)
}

function rateLimitMessage(seconds?: number) {
  return seconds
    ? `Çok fazla istek gönderildi. Lütfen ${seconds} saniye sonra tekrar deneyin.`
    : 'Çok fazla istek gönderildi. Lütfen biraz sonra tekrar deneyin.'
}

function defaultCode(status: number) {
  if (status === 401) return 'auth.unauthenticated'
  if (status === 403) return 'auth.forbidden'
  if (status === 404) return 'resource.not_found'
  if (status === 429) return 'rate_limit.exceeded'
  if (status >= 500) return 'server.error'
  return 'request.failed'
}

function defaultTitle(status: number) {
  if (status === 401) return 'Giriş yapmanız gerekiyor.'
  if (status === 403) return 'Bu işlem için yetkiniz yok.'
  if (status === 404) return 'Kayıt bulunamadı.'
  if (status === 429) return 'Çok fazla istek gönderildi.'
  if (status >= 500) return 'Sunucuda beklenmeyen bir hata oluştu.'
  return 'İşlem tamamlanamadı.'
}
