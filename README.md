# Öğrenci Danışman Otomasyon Sistemi

Okul danışmanlarının sorumlu oldukları öğrencilerin bilgilerini güncel olarak takip edebildiği web platformu.
Roller: **Admin**, **Okul Yetkilisi**, **Danışman**, **Öğrenci**. Ayrıntılı plan için [PLAN.md](PLAN.md),
mimari ve güvenlik kararları için [docs/MIMARI.md](docs/MIMARI.md) dosyalarına bakın.

## Teknolojiler
- **Frontend:** React + TypeScript + Vite, MUI (arayüz bileşenleri), React Router, TanStack Query (sunucu verisi), React Hook Form + Zod (formlar)
- **Backend:** ASP.NET Core (.NET 10), Clean Architecture, EF Core, ASP.NET Core Identity, JWT, FluentValidation, Serilog
- **Veritabanı:** PostgreSQL 17
- **E-posta:** outbox + SMTP (MailKit, yerelde Mailpit) veya Brevo HTTP API'si (canlıda)
- **Çalıştırma:** Docker Compose
- **Canlı:** Vercel (frontend) + Render (API, Docker) + Neon (PostgreSQL), ücretsiz planlar: [docs/CANLI.md](docs/CANLI.md)

## Hızlı Başlangıç (Docker)
```bash
cp .env.example .env      # ardından .env içindeki değerleri doldurun (aşağıya bakın)
docker compose up --build
```

| Adres | Ne var? |
|---|---|
| http://localhost:8080 | Uygulama |
| http://localhost:8080/api/health | API sağlık kontrolü (veritabanı dahil) |
| http://localhost:8080/api/docs | Etkileşimli API dokümantasyonu (`.env` içinde `API_DOCS_ENABLED=true` ise) |
| http://localhost:8025 | Mailpit: sistemin gönderdiği e-postalar (doğrulama, davet, şifre sıfırlama) |

`.env` içinde doldurulması **zorunlu** değerler:

| Değişken | Ne işe yarar | Nasıl üretilir |
|---|---|---|
| `POSTGRES_PASSWORD` | Veritabanı şifresi | Güçlü bir şifre |
| `JWT_SIGNING_KEY` | Giriş token'larını imzalar | `openssl rand -base64 48` |
| `ENCRYPTION_KEY` | TC kimlik no, danışman notları ve kuyruktaki e-postaları şifreler | `openssl rand -base64 32` |
| `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` | İlk Admin hesabı (ilk girişte şifre değiştirilir) | En az 10 karakter, büyük/küçük harf ve rakam |

İsteğe bağlı: `APP_PUBLIC_BASE_URL` (e-postalardaki bağlantıların adresi), `SMTP_*` (gerçek e-posta sunucusu; boşsa Mailpit),
`EMAIL_PROVIDER=Brevo` + `BREVO_API_KEY` (canlıdaki gibi Brevo ile göndermeyi yerelde denemek için),
`REGISTRATION_EMAIL_DOMAIN` (öğrenci kaydını okul e-postasıyla sınırlar), `SCHOOL_REGISTRY_*` (okul öğrenci bilgi sistemi bağlantısı;
şimdilik `Mock` = deneme verisi). Hepsi `.env.example` içinde açıklamalı.

### Okul öğrenci bilgi sisteminden aktarım
Öğrenciler okulun sisteminden web servisiyle aktarılır. Okulun API anahtarı ve belgeleri gelene kadar **deneme verisi** (29 kayıt:
yeni, güncellenecek, hatalı, çakışan ve mezun örnekleri) kullanılır. Akış: `POST /api/v1/imports/school-registry` → önizleme arka planda
hazırlanır → satırlar incelenir → `POST /api/v1/imports/{id}/commit` → arka planda uygulanır, yeni öğrencilere davet e-postası gider.

> ⚠️ `ENCRYPTION_KEY` kaybolursa şifreli alanlar bir daha okunamaz. Canlı ortamın anahtarını güvenli bir yerde yedekleyin.

### Demo verisi (yerel deneme ve canlı demo)
`.env` içinde `SEED_DEMO_DATA=true` ve `SEED_DEMO_PASSWORD=...` verilirse ilk açılışta 2 fakülte, 3 bölüm ve aşağıdaki hesaplar oluşur
(yalnızca veritabanında hiç fakülte yokken). Tüm demo hesaplarının şifresi `SEED_DEMO_PASSWORD`'dür. Canlı demo sisteminde de açıktır;
ortak şifre yalnızca denemesine izin verilen kişilere verilir. Veriler sahtedir, `*@demo.local` adreslerine e-posta gönderilmez:

| E-posta | Rol | Not |
|---|---|---|
| `yetkili@demo.local` | Okul Yetkilisi | |
| `danisman1@demo.local` | Danışman | Dr. Öğr. Üyesi Ayşe Yılmaz, 2 öğrencisi var |
| `danisman2@demo.local` | Danışman | Doç. Dr. Mehmet Demir, 1 öğrencisi var |
| `ogrenci1@demo.local` … `ogrenci3@demo.local` | Öğrenci | Onaylı, danışmanı atanmış |
| `ogrenci4@demo.local` | Öğrenci | Kaydı Öğrenci İşleri onayını bekliyor |

## Ekranlar
Menü role göre değişir; her sayfa ve her API isteği ayrıca backend'de yetki kontrolünden geçer.

| Adres | Ekran | Kim kullanır |
|---|---|---|
| `/giris`, `/sifre-unuttum` | Giriş, şifre sıfırlama bağlantısı isteme | Herkes |
| `/kayit` | Öğrencinin kendi kaydı (5 adım: hesap, kimlik, okul, iletişim ve veli, KVKK onayı) | Herkes |
| `/eposta-dogrula`, `/sifre-sifirla`, `/davet` | E-postadaki bağlantıların açtığı sayfalar | Herkes |
| `/sifre-degistir` | Şifre değiştirme (ilk girişte zorunlu) | Giriş yapmış herkes |
| `/bilgilerim` | Kayıt durumu, bilgileri güncelleme, danışman bilgileri | Öğrenci |
| `/ogrenciler`, `/ogrenciler/:id` | Öğrenci listesi (filtre, arama, Excel/PDF) ve detayı; danışman için notlar | Admin, Okul Yetkilisi, Danışman (kendi öğrencileri) |
| `/ogrenciler/yeni`, `/ogrenciler/:id/duzenle` | Öğrenci ekleme ve düzeltme; onay/ret, akademik durum, danışman atama/aktarma detay sayfasında | Admin, Okul Yetkilisi |
| `/danismanlar` | Danışman listesi (hesap açma/düzenleme yalnızca Admin) | Admin, Okul Yetkilisi |
| `/aktarimlar`, `/aktarimlar/:id` | Okul sisteminden aktarım: önizleme → onay | Admin, Okul Yetkilisi |
| `/profilim` | Ofis ve görüşme bilgileri | Danışman |
| `/panel`, `/loglar`, `/kullanicilar`, `/fakulteler` | Yönetim paneli, log kayıtları (kişiye göre arama, Excel), kullanıcılar, fakülte ve bölümler | Admin |
| `/cop-kutusu` | Silinen öğrenci ve danışmanlar; geri alma (silme düğmesi öğrenci detayında ve danışman listesinde) | Admin |

## API
Tüm uç noktalar `/api/v1` altındadır. Hata yanıtları standart biçimdedir (RFC 9457): `{ title, status, detail, code, traceId, errors? }`.
Ayrıntılı ve denenebilir liste için `/api/docs` sayfasına bakın.

| Grup | Uç noktalar | Kim kullanır |
|---|---|---|
| Giriş | `POST auth/login`, `refresh`, `logout`, `change-password`, `GET auth/me` | Herkes |
| Hesap e-postaları | `POST auth/forgot-password`, `reset-password`, `confirm-email`, `resend-confirmation`, `accept-invitation` | Herkes |
| Kayıt | `POST registrations`, `GET legal/kvkk`, `GET faculties` | Giriş yapmadan |
| Öğrencinin kendisi | `GET me/student`, `PUT me/student/contact`, `PUT me/student/registration`, `POST me/student/resubmit`, `GET me/student/advisor` | Öğrenci |
| Danışmanın kendisi | `GET/PUT me/advisor` | Danışman |
| Öğrenciler | `GET students`, `GET students/{id}` | Admin, Okul Yetkilisi, Danışman (yalnızca kendi öğrencileri) |
| Öğrenci yönetimi | `POST students`, `PUT students/{id}`, `POST students/{id}/approve`, `reject`, `PUT students/{id}/academic-status`, `PUT students/{id}/advisor`, `GET students/{id}/advisor-history`, `GET students/{id}/registry-match` | Admin, Okul Yetkilisi |
| Dışa aktarma | `GET students/export?format=xlsx` veya `pdf` (listeyle aynı filtreler) | Admin, Okul Yetkilisi, Danışman (yalnızca kendi öğrencileri) |
| Danışman notları | `GET/POST students/{id}/notes`, `PUT/DELETE students/{id}/notes/{noteId}` | Yalnızca öğrencinin şu anki danışmanı |
| Okul sisteminden aktarım | `POST imports/school-registry`, `GET imports`, `GET imports/{id}`, `GET imports/{id}/rows`, `POST imports/{id}/commit`, `cancel` | Admin, Okul Yetkilisi |
| Danışmanlar | `GET advisors`, `GET advisors/{id}` · `POST advisors`, `PUT advisors/{id}` | Admin + Okul Yetkilisi · yalnızca Admin |
| Kullanıcılar | `GET users`, `POST users`, `POST users/{id}/deactivate`, `activate`, `password-reset` | Admin |
| Fakülte / bölüm | `POST faculties`, `PUT faculties/{id}`, `POST departments`, `PUT departments/{id}` | Admin |
| Admin paneli | `GET admin/dashboard`, `GET admin/audit-logs` (tarih, kategori, işlem, tablo, kullanıcı, öğrenciye göre filtre), `GET admin/audit-logs/{id}`, `GET admin/audit-logs/export` | Admin |
| Çöp kutusu | `GET trash?type=Student\|Advisor`, `POST trash/students/{id}`, `POST trash/students/{id}/restore`, `POST trash/advisors/{id}`, `POST trash/advisors/{id}/restore` | Admin |

## Yerel Geliştirme (Docker'sız)
Veritabanı ve Mailpit Docker'da, API doğrudan bilgisayarda çalışır. Ayarlar **user-secrets** ile verilir
(bilgisayarınızda, proje dışında saklanır, GitHub'a gitmez):
```bash
docker compose up -d db mailpit

cd backend
dotnet user-secrets --project src/StudentAdvisory.Api set "ConnectionStrings:Default" "Host=127.0.0.1;Port=5433;Database=student_advisory;Username=student_advisory;Password=<.env'deki POSTGRES_PASSWORD>"
dotnet user-secrets --project src/StudentAdvisory.Api set "Jwt:SigningKey" "<.env'deki JWT_SIGNING_KEY>"
dotnet user-secrets --project src/StudentAdvisory.Api set "Encryption:Key" "<.env'deki ENCRYPTION_KEY>"
dotnet run --project src/StudentAdvisory.Api     # http://localhost:5263 (dokümantasyon: /api/docs)

# Frontend (ayrı terminalde)
cd frontend
npm install
npm run dev                                       # http://localhost:5173
```

Frontend geliştirme sunucusu `/api` isteklerini `http://localhost:5263` adresindeki API'ye yönlendirir (`vite.config.ts`).
Tarayıcıda `http://localhost:5173` adresini kullanın (oturum çerezi aynı adresten sunulan API ile çalışır).

### API sözleşmesi ve frontend tipleri
Frontend'deki istek/yanıt tipleri elle yazılmaz, backend'in API sözleşmesinden (OpenAPI) üretilir:
`frontend/src/api/openapi.json` (sözleşmenin kopyası) → `npm run api:types` → `frontend/src/api/types.gen.ts`.
Backend'de bir istek/yanıt modeli değişirse `ApiContractTests` testi kırmızı olur. Güncellemek için:
```bash
cd backend && UPDATE_API_CONTRACT=1 dotnet test --filter ApiContractTests   # sözleşme kopyasını yeniler
cd ../frontend && npm run api:types                                         # tipleri yeniden üretir
npx tsc -b                                                                  # etkilenen ekranları gösterir
```
CI, üretilen tiplerin sözleşmeyle aynı olduğunu da kontrol eder (`npm run api:check`).

### Veritabanı şemasını değiştirmek (migration)
Domain modelinde değişiklik yaptıktan sonra yeni bir migration eklenir (var olan migration'lar **değiştirilmez**):
```bash
cd backend
dotnet ef migrations add <DegisiklikAdi> -p src/StudentAdvisory.Infrastructure -s src/StudentAdvisory.Api -o Persistence/Migrations
```
Migration'lar uygulama açılırken otomatik uygulanır. Migration eklemeyi unutursanız CI kırmızı olur.
(`dotnet ef` yoksa: `dotnet tool install -g dotnet-ef`)

### NuGet paketleri
Sürümler yalnızca `backend/Directory.Packages.props` dosyasında tanımlıdır; tüm projeler aynı sürümü kullanır.
`packages.lock.json` dosyaları dolaylı bağımlılıkları da sabitler; paket ekleyip çıkardıktan sonra `dotnet restore` ile güncellenir ve commit'lenir.

## Testler
```bash
cd backend && dotnet test     # Docker açık olmalı: testler gerçek bir PostgreSQL container'ı başlatır
cd frontend && npm test       # ekran ve kural testleri (Vitest + Testing Library, backend taklit edilir)
```

### Uçtan uca testler (Playwright)
Gerçek tarayıcıyla gerçek sistem denenir: giriş/çıkış, kayıt → e-posta doğrulama (Mailpit) → onay → danışman ataması,
yetki sınırları (aktarma sonrası eski danışmanın 403 alması dahil), güvenlik başlıkları ve cookie bayrakları, XSS,
erişilebilirlik (axe, WCAG 2.1 AA) ve telefon görünümü. Testler geliştirme sistemine dokunmaz; ayrı bir test sistemi kurulur
(`e2e/e2e.env`, port 8180, yalnızca test anahtarları):
```bash
docker compose -p ogrenci-e2e --env-file e2e/e2e.env up -d --build   # test sistemini kur
cd e2e && npm ci && npx playwright install chromium                   # ilk seferde
npx playwright test                                                   # testleri çalıştır (rapor: npx playwright show-report)
docker compose -p ogrenci-e2e --env-file e2e/e2e.env down -v          # test sistemini sil
```
İlk test, Admin'in ilk girişte şifre değiştirmesini dener; tekrar çalıştırmadan önce sistemi `down -v` ile sıfırlamak en temizidir.

### Güvenlik taraması ve yük testi
CI'da gitleaks (gizli bilgi), Trivy (imaj açıkları) ve OWASP ZAP (çalışan sistem) taramaları çalışır; yük testi k6 ile elle yapılır.
Nasıl çalıştırılacakları, son sonuçlar ve bilinçli olarak kabul edilen riskler: [docs/GUVENLIK_TESTLERI.md](docs/GUVENLIK_TESTLERI.md).

## Canlı Ortam
Canlı demo sistemi: Vercel (sayfalar + `/api` yönlendirmesi) → Render (API) → Neon (PostgreSQL), e-postalar Brevo ile; hepsi Frankfurt'ta.
Ayarlar kodda durur (`frontend/vercel.json`, `frontend/middleware.ts`, `render.yaml`), gizli değerler yalnızca servis panellerindedir.
Kurulum adımları, ücretsiz plan sınırları, yedekleme (`scripts/neon-yedek.ps1`) ve sorun giderme: [docs/CANLI.md](docs/CANLI.md).

## Proje Yapısı
```
backend/
  src/StudentAdvisory.Domain          İş varlıkları ve kuralları (Öğrenci, Danışman, Atama...), dış bağımlılık yok
  src/StudentAdvisory.Application     İş akışları (servisler), istek/yanıt modelleri, doğrulama kuralları
  src/StudentAdvisory.Infrastructure  Veritabanı (EF Core), Identity, JWT, şifreleme, e-posta, seed
  src/StudentAdvisory.Api             HTTP uç noktaları, yetkilendirme, hata biçimi, güvenlik başlıkları, hız sınırı
  tests/StudentAdvisory.Tests         Entegrasyon ve birim testleri (xUnit + Testcontainers)
frontend/
  src/api          API istemcisi (oturum yenileme, hata biçimi), uç noktalar, üretilen tipler
  src/app          Tema, sayfa yolları, ana yerleşim (rol bazlı menü)
  src/auth         Oturum yönetimi, sayfa korumaları (giriş / rol)
  src/components   Ortak bileşenler (form alanları, hata kutuları, durum etiketleri...)
  src/features     Ekranlar (auth, registration, students, notes, me, advisors, imports, users, organization, admin, trash)
  src/lib          Doğrulama kuralları (backend ile aynı), biçimlendirme, Türkçe etiketler
  vercel.json      Canlı (Vercel) ayarları: güvenlik başlıkları, yönlendirmeler, önbellek
  middleware.ts    Canlıda /api isteklerini Render'a ileten ara kod (gizli anahtar + kullanıcı IP'si)
e2e/        Uçtan uca testler (Playwright + axe) ve test sisteminin ayarları (e2e.env)
load/       Yük testi (k6)
security/   OWASP ZAP tarama kuralları (kabul edilen riskler gerekçeleriyle)
scripts/    Canlı ortam araçları: gizli değer üretme, veritabanı yedeği (PowerShell)
render.yaml Canlı API'nin Render ayarları (Blueprint)
docs/       Mimari ve güvenlik kararları, canlı ortam rehberi, güvenlik testleri ve sonuçları, oturum devri
```
