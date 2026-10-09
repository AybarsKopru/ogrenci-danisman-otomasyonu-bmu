/**
 * Yük testi (k6). Okulda bir dönem başı yoğunluğunu taklit eder: aynı anda çok sayıda danışman öğrenci listesine ve
 * detaylarına bakar, Öğrenci İşleri liste/filtre kullanır, öğrenciler kendi bilgilerini açar, bir yandan da girişler yapılır.
 *
 * YALNIZCA test sistemine karşı çalıştırılır (README "Yük testi"): canlı sisteme yük testi yapılmaz.
 * Test sisteminde hız sınırı yükseltilir; aksi halde kullanıcı başına dakikada 300 istek sınırı (429) ölçümü bozar.
 *
 * Eşikler aşılırsa k6 hata koduyla biter:
 *   - hatalı yanıt oranı %1'in altında
 *   - okuma isteklerinin %95'i 500 ms'nin altında, girişlerin %95'i 1,5 sn'nin altında (şifre özeti bilinçli olarak yavaştır)
 */
import { check, fail, sleep } from 'k6'
import http from 'k6/http'

const BASE_URL = __ENV.BASE_URL || 'http://127.0.0.1:8180'
const PASSWORD = __ENV.DEMO_PASSWORD || 'E2e-Demo-Sifre-2026'
/** Ana senaryodaki en yüksek eşzamanlı kullanıcı sayısı */
const PEAK = Number(__ENV.PEAK_USERS || 60)

export const options = {
  scenarios: {
    danismanlar: {
      executor: 'ramping-vus',
      exec: 'advisor',
      stages: [
        { duration: '30s', target: Math.round(PEAK * 0.6) },
        { duration: '2m', target: Math.round(PEAK * 0.6) },
        { duration: '20s', target: 0 },
      ],
    },
    ogrenci_isleri: {
      executor: 'ramping-vus',
      exec: 'staff',
      stages: [
        { duration: '30s', target: Math.round(PEAK * 0.2) },
        { duration: '2m', target: Math.round(PEAK * 0.2) },
        { duration: '20s', target: 0 },
      ],
    },
    ogrenciler: {
      executor: 'ramping-vus',
      exec: 'student',
      stages: [
        { duration: '30s', target: Math.round(PEAK * 0.2) },
        { duration: '2m', target: Math.round(PEAK * 0.2) },
        { duration: '20s', target: 0 },
      ],
    },
    // Girişler: saniyede 2 (dakikada 120) giriş; şifre doğrulamanın sunucuya etkisini ölçer
    girisler: { executor: 'constant-arrival-rate', exec: 'login', rate: 2, timeUnit: '1s', duration: '2m', startTime: '30s', preAllocatedVUs: 10 },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{tur:okuma}': ['p(95)<500'],
    'http_req_duration{tur:giris}': ['p(95)<1500'],
    checks: ['rate>0.99'],
  },
  summaryTrendStats: ['avg', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
}

const json = { headers: { 'Content-Type': 'application/json' }, tags: { tur: 'giris' } }

function signIn(email) {
  const response = http.post(`${BASE_URL}/api/v1/auth/login`, JSON.stringify({ email, password: PASSWORD }), json)
  if (response.status !== 200) fail(`${email} girişi başarısız: HTTP ${response.status}`)
  return response.json('accessToken')
}

/** Test başında her rol için bir kez giriş yapılır (access token 15 dk geçerli; test bundan kısa sürer). */
export function setup() {
  const official = signIn('yetkili@demo.local')
  const advisors = ['danisman1@demo.local', 'danisman2@demo.local'].map((email) => {
    const token = signIn(email)
    const list = http.get(`${BASE_URL}/api/v1/students?pageSize=50`, auth(token))
    return { token, studentIds: list.json('items').map((item) => item.id) }
  })
  const students = ['ogrenci1@demo.local', 'ogrenci2@demo.local', 'ogrenci3@demo.local'].map(signIn)
  return { official, advisors, students }
}

function auth(token, name) {
  return { headers: { Authorization: `Bearer ${token}` }, tags: { tur: 'okuma', name: name ?? 'diger' } }
}

const pick = (items) => items[Math.floor(Math.random() * items.length)]

export function advisor(data) {
  const { token, studentIds } = data.advisors[__VU % data.advisors.length]
  const list = http.get(`${BASE_URL}/api/v1/students?page=1&pageSize=20`, auth(token, 'ogrenci-listesi'))
  check(list, { 'danışman listesi 200': (r) => r.status === 200 })
  sleep(1 + Math.random() * 2)
  if (studentIds.length > 0) {
    const id = pick(studentIds)
    check(http.get(`${BASE_URL}/api/v1/students/${id}`, auth(token, 'ogrenci-detayi')), { 'öğrenci detayı 200': (r) => r.status === 200 })
    sleep(1 + Math.random() * 2)
    check(http.get(`${BASE_URL}/api/v1/students/${id}/notes?page=1&pageSize=10`, auth(token, 'notlar')), { 'notlar 200': (r) => r.status === 200 })
  }
  sleep(2 + Math.random() * 3)
}

export function staff(data) {
  const searches = ['', 'search=ali', 'search=2024', 'registrationStatus=PendingApproval', 'sort=name']
  const list = http.get(`${BASE_URL}/api/v1/students?page=1&pageSize=20&${pick(searches)}`, auth(data.official, 'ogrenci-listesi'))
  check(list, { 'yetkili listesi 200': (r) => r.status === 200 })
  sleep(1 + Math.random() * 2)
  check(http.get(`${BASE_URL}/api/v1/advisors?pageSize=20`, auth(data.official, 'danisman-listesi')), { 'danışman listesi 200': (r) => r.status === 200 })
  sleep(2 + Math.random() * 3)
}

export function student(data) {
  const token = pick(data.students)
  check(http.get(`${BASE_URL}/api/v1/me/student`, auth(token, 'bilgilerim')), { 'bilgilerim 200': (r) => r.status === 200 })
  sleep(1 + Math.random() * 2)
  check(http.get(`${BASE_URL}/api/v1/me/student/advisor`, auth(token, 'danismanim')), { 'danışmanım 200': (r) => r.status === 200 })
  sleep(3 + Math.random() * 4)
}

export function login() {
  const email = pick(['danisman1@demo.local', 'danisman2@demo.local', 'yetkili@demo.local', 'ogrenci1@demo.local'])
  const response = http.post(`${BASE_URL}/api/v1/auth/login`, JSON.stringify({ email, password: PASSWORD }), json)
  check(response, { 'giriş 200': (r) => r.status === 200 })
}
