# Güncel Durum ve Oturum Devri

> Her çalışma oturumunun sonunda güncellenir. Yeni oturumda "nerede kalmıştık?" sorusunun cevabı buradadır.
> Son güncelleme: 2026-10-22 (çöp kutusu + log ekranı canlıya alındı; site 2026-10-12'den beri canlıda, Aşama 7 kapanış belgeleri `docs/canli-kurulum` branch'inde bekliyor)

## Projenin amacı
Okuldaki danışman hocaların, sorumlu oldukları öğrencilerin kayıt bilgilerini güncel olarak takip ettiği bir web platformu.
- Platform okulda **gerçekten kullanılacak**. Bu yüzden KVKK, güvenlik ve "kurumsal kalite" şart.
- Roller: Admin, Okul Yetkilisi, Danışman, Öğrenci (ayrıntısı PLAN.md'de).
- Öğrenci kendisi kayıt olur ve bilgilerini günceller. Danışman yalnızca kendi öğrencilerini görür ve onlar için özel notlar tutar.
- Öğrenci yükleme, okulun sisteminden API anahtarıyla yapılır. Anahtar gelene kadar mock veri kullanılıyor.

## Tamamlananlar (hepsi main'de, CI yeşil)
| Aşama | PR | Özet |
|---|---|---|
| 0 Kurulum | — | İskelet, Docker Compose (db, api, web, mailpit), CI |
| 1 Backend temeli | `feature/auth` | Domain modelleri, EF Core + Postgres, Identity, JWT + dönen refresh cookie, roller, TC şifreleme |
| 2 İş kuralları | `feature/business-rules` | Öğrencinin kendi kaydı + e-posta doğrulama + onay/ret; personel davet e-postası; şifre sıfırlama; öğrenci/danışman/kullanıcı/fakülte/bölüm yönetimi; atama/aktarma; hata biçimi, hız sınırı, güvenlik başlıkları, e-posta outbox |
| 3 Notlar + aktarım | #14 | Şifreli danışman notları (aktarmayla yeni danışmana geçer); okul sisteminden önizle→onayla aktarımı (mock); Excel/PDF dışa aktarma (TC ve veli bilgisi olmadan) |
| 4 Audit log + panel | #15 | Otomatik ve değiştirilemez log (DB tetikleyicisi); güvenlik ve kişisel veri erişim olayları; TC maskeli, not içeriği `[gizli]`; `GET /api/v1/admin/dashboard`, `GET /api/v1/admin/audit-logs` |
| 5 Frontend | #19 | Tüm roller için ekranlar (README "Ekranlar" tablosu); oturum yönetimi (token bellekte, sekmeler arası yenileme kilidi); sözleşmeden üretilen API tipleri + sözleşme testi; 63 frontend + 188 backend testi |
| 6 Sertleştirme + testler | #23 | Yeni görünüm; hareketsizlikte otomatik çıkış; 38 Playwright uçtan uca testi (kayıt→doğrulama→onay, 403 sınırları, aktarma, güvenlik başlıkları, XSS, axe, mobil) CI'da; gitleaks/Trivy/ZAP taramaları (`security.yml`); k6 yük testi. Sonuçlar: docs/GUVENLIK_TESTLERI.md |
| Canlı öncesi inceleme | `feature/pre-deploy-hardening` | Baştan sona güvenlik incelemesi + 45 canlı saldırı denemesi. Düzeltilenler: Data Protection anahtarları veritabanında şifreli; 7 günde doğrulanmayan öz kayıtlar siliniyor (TC işgaline karşı); `App:PublicBaseUrl` yalnızca https; istek gövdesi en fazla 1 MB. 198 backend + 67 frontend testi |
| Bağımlılıklar | #29 | GitHub Actions (checkout 7, setup-node/dotnet 6, upload-artifact 6), backend test paketleri, jsdom 30 |
| 7 Deploy — kod | `feature/deploy` | Vercel ayarları + ara kod, API doğrudan erişim koruması, Brevo gönderici, `render.yaml`, yedek/anahtar betikleri, docs/CANLI.md |
| Çöp kutusu + loglar | `feature/silme-ve-loglar` | Admin öğrenci/danışman siler (gerekçeli, geri alınabilir çöp kutusu; kalıcı silme yok, hesap kapanır); log ekranı Türkçe (`AuditLabels`) ve Excel'e aktarılır; .NET 10.0.13 güvenlik güncellemesi. 235 backend + 85 frontend + 39 uçtan uca test (MIMARI.md §6, §10) |

Ek olarak GitHub'da `main` korumalı: yalnızca PR ile ve 6 yeşil kontrolle (backend, frontend, docker, gitleaks, trivy, zap) değişiklik girer.

## Sıradaki iş: Aşama 7 — hesapların açılması ve canlı kurulum
Kod tarafı bitti (`feature/deploy`). Kalan adımlar kullanıcıyla birlikte, **docs/CANLI.md §2**'deki sırayla yapılır:
1. `scripts/canli-anahtarlar.ps1` → gizli değerler `Belgeler\ogrenci-danisman-canli-anahtarlar.txt`'ye (repo dışı, ekrana yazılmaz).
   Kullanıcı `Encryption__Key`'i ayrıca güvenli bir yere yedekler.
2. Vercel proje adı ve Render servis adı seçilir (adresler birbirine yazılacak).
3. Kullanıcı hesap açar (hepsi GitHub ile, **kartsız**; kart isteyen ekranda durulur): Neon (Postgres 17, Frankfurt, havuzsuz adres) →
   Brevo (ayrı Gmail gönderici + API anahtarı) → Render (Blueprint, `render.yaml`) → Vercel (Root Directory `frontend`, değişkenler yalnızca Production).
4. Brevo'ya Render'ın çıkış IP'leri eklenir (Render → Connect → Outbound); Brevo yeni IP'leri varsayılan olarak engelliyor.
5. İlk Admin girişi → şifre değişir → Render'dan `Seed__AdminPassword` silinir.
6. Canlı duman testi (CANLI.md §3) + hafif ZAP temel taraması. Yük testi yapılmaz (Render ücretsiz 0,1 CPU).
7. CLAUDE.md'de Aşama 7 işaretlenir, bu belge güncellenir.

Bu oturumda verilen kararlar (2026-10-11):
- **Canlıda demo hesaplar açık** (`Seed__DemoData=true`, güçlü ortak şifre `Seed__DemoPassword`; yalnızca denemesine izin verilen kişilere verilir).
- Güvenlik taramaları (gitleaks, trivy, zap) zorunlu kontrol yapıldı: main'e artık 6 yeşil kontrolle girilir.
- Dependabot: güvenli 6 güncelleme #29 ile alındı; nginx 1.31 (mainline), Node 25 (LTS değil), @types/node 26 (Node 22 ile uyumsuz) kapatıldı.

Kodda yapılanlar (ayrıntı docs/CANLI.md, MIMARI.md §11-12, §15):
- `frontend/vercel.json` (nginx ile aynı güvenlik başlıkları; `vercel.test.ts` ikisini karşılaştırır), `frontend/middleware.ts`
  (`/api/*` → Render; gizli anahtar + Vercel'in doğruladığı kullanıcı IP'si; `regions: fra1`).
- API `EdgeProxyMiddleware`: `ReverseProxy:SharedSecret` doluysa anahtarsız istek `403 proxy.direct_access_denied`; yalnızca `/api/health/live` açık.
- Brevo gönderici (`Email:Provider=Brevo`); `*.local`/`*.test`/`example.com` adreslerine gönderim yok (demo hesapları geri dönmesin).
- Plana eklenenler (kullanıcıya söylendi): IPv6 hız sınırı /64 bloğuyla; Neon `SSL Mode=VerifyFull` + `Channel Binding=Require` (plandaki `Require`
  yerine); Render sağlık kontrolü veritabanına dokunmaz (Neon uyuyabilsin); Render `checksPass`; Vercel değişkenleri yalnızca Production;
  arka plan işlerinde zaman aşımı uygulamayı durdurmuyor (hata düzeltmesi); haftalık yedek betiği `scripts/neon-yedek.ps1`.
- Bilinen sınırlamalar (CANLI.md §2.4): Brevo ücretsizde bağlantı takibi kapatılamıyor, Gmail gönderen adresi değiştirilebilir, spam riski.
- 222 backend + 78 frontend + 38 uçtan uca test geçiyor.
- Aşama 6'dan not: Render ücretsiz plan çok zayıf (0,1 CPU); yerel yük testi sonuçları canlıya aktarılamaz.

## Bekleyen konular
- **Hesap silme (KVKK silme hakkı):** Şu an yalnızca doğrulanmamış öz kayıtlar silinir; diğer hesaplar pasifleştirilir, loglar silinemez.
  Öğrenci kayıtlarının yasal saklama süresi okulun hukuk birimiyle netleşince silme/anonimleştirme kuralı yazılacak.
- **Webhook imzası:** Sistemde dışarıdan gelen webhook yok. Okulun API'si ileride bildirim (webhook) gönderecekse HMAC imzası + zaman damgası doğrulanmalı.
- **Dependabot PR'ları:** Canlıdan sonra denenecek 3 büyük sürüm açık: TypeScript 7 (#9 frontend, #24 e2e; yeni Go tabanlı derleyici) ve
  React Router 8 (#21). Kullanıcı onayı olmadan merge edilmez. Dependabot `@types/node` ana sürümü önermez (Node 22 ile aynı kalmalı).
- **Node sürümü:** Derleme, CI ve Vercel Node 22 kullanıyor (`engines: 22.x`); Node 22'nin desteği 2027-04-30'da bitiyor → o tarihten önce
  LTS sürüme (24 veya 26) birlikte geçilmeli (Dockerfile, ci.yml, package.json `engines`, `@types/node`).
- **Arka plan işleri ve Neon:** E-posta/aktarım işleri Render uyanıkken veritabanını birkaç saniyede bir sorgular (Neon uyanık kalır). Normal demo
  kullanımında sorun değil; Neon aylık süresi yetmezse işlerin "iş gelince uyan" (sinyal) yapısına geçirilmesi değerlendirilebilir.
- **Okulun gerçek API'si:** Anahtar ve belgeler bekleniyor. Gelince `ISchoolRegistryClient` için HTTP uygulaması yazılacak.
- **KVKK log saklama süresi:** Okulla karar verilecek. Şu an loglar silinmiyor.
- **KVKK aydınlatma metni** taslak; okulun hukuk birimi onaylamalı (metin değişince `Registration:KvkkConsentVersion` artırılır).
- **Yerel demo verisi:** Aşama 5 denemesinde "Deneme Arayüzoğlu" (`arayuz.deneme@demo.local`) adlı onay bekleyen bir test öğrencisi oluştu.
  Demo Admin hesabının ilk girişte şifre değiştirme adımı daha önce geçildi; o ekranı görmek için `docker compose down -v` ile veritabanı sıfırlanabilir
  (demo verisi yeniden oluşur).

## Çalışma şekli (kullanıcı tercihleri)
- Türkçe ve basit anlat; kullanıcı Claude Code'u yeni öğreniyor.
- Her aşama sonunda neyin neden yapıldığını, nasıl denendiğini ve sıradaki adımı **detaylı ama teknik olmayan** bir dille anlat.
- Plana yapılan her ekleme açıkça söylenmeli.
- Kullanıcı komut vermeden sonraki aşamaya geçme.
- Akış: branch → testler → PR → CI yeşil → merge → main CI kontrolü. Commit mesajları Türkçe Conventional Commits olmalı.

## Pratik notlar
- API değişince `docker compose up -d --build api`, frontend değişince `docker compose up -d --build web`.
- Elle deneme yaparken giriş hız sınırı geçerli: dakikada 10 istek.
- Python deneme betiklerinde token'ı `token=` adlı parametreyle ver.
- Geçici betikler scratchpad'de tutulur, repoya girmez.
- Tarayıcıda deneme: `http://127.0.0.1:8080`. E-postalardaki bağlantılar `localhost:8080` ile gelir; açılmazsa `127.0.0.1` ile değiştir.
