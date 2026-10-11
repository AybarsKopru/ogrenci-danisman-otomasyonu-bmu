// Vercel Routing Middleware: canlıda /api/* isteklerini Render'daki API'ye iletir (yerelde nginx'in yaptığı iş).
// Frontend ve API aynı adresten sunulur: refresh cookie'si (SameSite=Strict) çalışır, CORS gerekmez.
//
// İletilen her isteğe iki başlık eklenir:
//  - Gizli anahtar: API yalnızca bu anahtarı taşıyan istekleri kabul eder. Render adresine doğrudan gelen
//    (Vercel'i atlayan) istekler reddedilir.
//  - Kullanıcının gerçek IP'si: API hız sınırını ve logları buna göre tutar. Vercel istemcinin gönderdiği
//    IP başlıklarını kendi gördüğü adresle ezer; bu yüzden değer sahtelenemez.
// Ayarlar (Vercel → Settings → Environment Variables, yalnızca Production): API_ORIGIN, API_PROXY_SECRET.
// Ayrıntı: docs/CANLI.md
import { ipAddress } from '@vercel/functions/headers'
import { rewrite } from '@vercel/functions/middleware'

/** API'nin beklediği gizli anahtar başlığı (backend: ReverseProxy:SharedSecret). */
export const PROXY_SECRET_HEADER = 'x-edge-proxy-secret'

/** İsteği yapan kişinin IP'si (backend: ReverseProxy:ClientIpHeader). */
export const CLIENT_IP_HEADER = 'x-edge-client-ip'

export const config = {
  matcher: '/api/:path*',
}

export default function middleware(request: Request): Response {
  const origin = apiOrigin(process.env.API_ORIGIN)
  const secret = process.env.API_PROXY_SECRET
  if (!origin || !secret) {
    // Ayar yoksa (ör. önizleme ortamları) istek hiçbir yere iletilmez
    return Response.json(
      {
        title: 'Hizmet kullanılamıyor',
        status: 503,
        detail: 'Sunucu bağlantısı yapılandırılmamış. Lütfen daha sonra tekrar deneyin.',
        code: 'proxy.not_configured',
      },
      { status: 503, headers: { 'content-type': 'application/problem+json', 'cache-control': 'no-store' } },
    )
  }

  const url = new URL(request.url)
  const destination = new URL(url.pathname + url.search, origin)

  const headers = new Headers(request.headers)
  // Host başlığı hedef adrese göre belirlenir (Render istekleri Host'a göre yönlendirir)
  headers.delete('host')
  // İstemcinin aynı adla gönderdiği değerler her zaman ezilir
  headers.set(PROXY_SECRET_HEADER, secret)
  const clientIp = ipAddress(request) ?? firstAddress(request.headers.get('x-vercel-forwarded-for'))
  if (clientIp) {
    headers.set(CLIENT_IP_HEADER, clientIp)
  } else {
    headers.delete(CLIENT_IP_HEADER)
  }

  return rewrite(destination, { request: { headers } })
}

/** Yalnızca https adresleri kabul edilir (gizli anahtar şifresiz bağlantıda gönderilmez). */
function apiOrigin(value: string | undefined): URL | undefined {
  if (!value) {
    return undefined
  }

  try {
    const url = new URL(value)
    return url.protocol === 'https:' ? url : undefined
  } catch {
    return undefined
  }
}

function firstAddress(header: string | null): string | undefined {
  return header?.split(',')[0]?.trim() || undefined
}
