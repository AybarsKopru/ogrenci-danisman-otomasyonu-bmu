import { vi } from 'vitest'

/**
 * Testlerde backend yerine geçen sahte API. "METHOD /yol" → yanıt eşlemesi alır; yoldaki :id gibi parçalar
 * her değerle eşleşir. Yapılan tüm istekler "calls" listesinde tutulur (testler gönderilen gövdeyi kontrol eder).
 */

export interface ApiCall {
  method: string
  path: string
  query: URLSearchParams
  body: unknown
  headers: Headers
}

export type Handler = (call: ApiCall, params: Record<string, string>) => Response | Promise<Response>
export type Handlers = Record<string, Handler | Response>

export const json = (status: number, body: unknown, headers: Record<string, string> = {}) =>
  new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json', ...headers },
  })

export const noContent = () => new Response(null, { status: 204 })

export const problem = (status: number, code: string, detail: string, errors?: Record<string, string[]>) =>
  json(status, { title: 'Hata', status, detail, code, traceId: 'test-trace-id', errors })

function compile(pattern: string) {
  const [method, path] = pattern.split(' ')
  const names: string[] = []
  const regex = new RegExp(
    `^${path.replace(/:[A-Za-z]+/g, (match) => {
      names.push(match.slice(1))
      return '([^/]+)'
    })}$`,
  )
  return { method, regex, names }
}

export function mockApi(handlers: Handlers) {
  const calls: ApiCall[] = []
  const routes = Object.entries(handlers).map(([pattern, handler]) => ({ ...compile(pattern), handler }))

  const fetchMock = vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
    const url = new URL(String(input), 'http://localhost')
    const method = (init.method ?? 'GET').toUpperCase()
    const call: ApiCall = {
      method,
      path: url.pathname,
      query: url.searchParams,
      body: typeof init.body === 'string' ? JSON.parse(init.body) : undefined,
      headers: new Headers(init.headers),
    }
    calls.push(call)

    for (const route of routes) {
      const match = route.method === method ? route.regex.exec(url.pathname) : null
      if (match) {
        const params = Object.fromEntries(route.names.map((name, index) => [name, decodeURIComponent(match[index + 1])]))
        return typeof route.handler === 'function' ? route.handler(call, params) : route.handler.clone()
      }
    }
    throw new Error(`Testte tanımlanmamış istek: ${method} ${url.pathname}`)
  })

  vi.stubGlobal('fetch', fetchMock)
  return {
    calls,
    fetch: fetchMock,
    /** Belirli bir uç noktaya yapılan istekler */
    callsTo: (method: string, path: string) => calls.filter((call) => call.method === method && call.path === path),
  }
}
