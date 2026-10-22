# Öğrenci Danışman Otomasyon Sistemi

Ayrıntılı plan, roller, veri modeli ve yol haritası: @PLAN.md
Mimari ve güvenlik kuralları (yeni kod bunlara uymalı): @docs/MIMARI.md
Oturum devri ve güncel durum (her oturum sonunda güncellenir): @docs/DURUM.md

## İletişim
- Kullanıcıyla Türkçe konuş. Kullanıcı Claude Code'u yeni öğreniyor, adımları kısaca açıkla.
- Kullanıcı "kurumsal kalite" istiyor (güvenlik, kalite, KVKK). Plana mantıklı eklemeler yapılabilir ama her eklemeyi kullanıcıya açıkça söyle.
- Bir aşama bitince bir sonrakine kullanıcı söylemeden geçme.

## Çalışma kuralları
- Her aşama ayrı branch'te yapılır (`feature/<ad>`). Bitince testler geçmeli; PR açılır, CI yeşil olunca main'e birleştirilir.
- `main` GitHub'da korumalı (ruleset "main-koruması", 2026-10-08): doğrudan push ve force push reddedilir; PR + 6 yeşil kontrol zorunlu (CI: backend, frontend, docker; güvenlik taraması: gitleaks, trivy, zap — 2026-10-11'den beri), branch main'le güncel olmalı, onay zorunlu değil (tek geliştirici).
- Commit mesajları Conventional Commits biçiminde ve Türkçe (`feat:`, `fix:`, `chore:`...).
- Gizli bilgiler yalnızca `.env` dosyasında tutulur, asla commit'lenmez.
- Yetki kontrolleri her zaman backend'de yapılır: rol politikası (Api) + kayıt bazlı kontrol (Application servisleri).
- Migration'lar yalnızca eklenir, var olanlar değiştirilmez. Paket sürümleri `backend/Directory.Packages.props` içinde; paket değişince `packages.lock.json` da commit'lenir.
- Yeni API uç noktaları: `/api/v1/...`, iş hataları `Result`/`Error` (kod + Türkçe mesaj), istekler FluentValidation ile doğrulanır, her kural testle korunur.

## Ortam notları
- Veritabanı host portu 5433 (5432'yi eski projenin `docker-db-1` container'ı kullanıyor).
- Uygulama: `docker compose up -d` → http://localhost:8080 · API dokümantasyonu: http://localhost:8080/api/docs · Gönderilen e-postalar (Mailpit): http://localhost:8025
- Backend testleri: `cd backend && dotnet test` (Docker açık olmalı, Testcontainers gerçek Postgres başlatır) · Frontend: `cd frontend && npm test` (+ `npm run lint`, `npx tsc -b`)
- Uçtan uca testler ayrı test sisteminde (port 8180, Mailpit 8125): `docker compose -p ogrenci-e2e --env-file e2e/e2e.env up -d --build`, sonra `cd e2e && npx playwright test`; tekrar çalıştırmadan önce `down -v` ile sıfırla (ilk test Admin şifresini değiştirir). Güvenlik taramaları ve yük testi: docs/GUVENLIK_TESTLERI.md
- Docker Desktop bu bilgisayarda `C:\Users\aybar\AppData\Local\Programs\DockerDesktop\Docker Desktop.exe` yolunda; kapalıysa testlerden önce başlatılmalı.
- API sözleşmesi (istek/yanıt modeli) değişince: `cd backend && UPDATE_API_CONTRACT=1 dotnet test --filter ApiContractTests`, ardından `cd frontend && npm run api:types` ve `npx tsc -b`. Frontend tipleri (`src/api/types.gen.ts`) elle düzenlenmez.
- Frontend değişince `docker compose up -d --build web`. Tarayıcıda denemek için `http://127.0.0.1:8080` (Chrome'da `localhost` bazen açılmıyor).
- MUI 9 kullanılıyor: eski `InputProps` / Checkbox `inputRef` yerine `slotProps`; Typography'de sistem prop'ları (`fontWeight=`) yok, `sx` kullanılır; bazı ikon adları değişti (`DeleteOutline` → `DeleteOutlineOutlined`).
- Git Bash'teki curl `localhost`'ta takılıyor (IPv6); komut satırından denerken `127.0.0.1` kullan.
- Elle API denerken giriş hız sınırına dikkat: aynı IP'den dakikada 10 giriş/kayıt/şifre isteği; aşılırsa 429 döner (token boş gelir).
- Bash heredoc'larında Türkçe karakter sorun çıkarabiliyor; dosyaları Write aracıyla yaz.
- API açılışta zorunlu ayarları doğrular: `.env`'de `JWT_SIGNING_KEY`, `ENCRYPTION_KEY` yoksa başlamaz. Yerel `.env`'de demo verisi ve API dokümantasyonu açık.
- Boş veritabanında ilk açılışta EF Core'un `__EFMigrationsHistory` için bir "Failed executing DbCommand" logu basması normal (migration yine uygulanır).
- Migration komutu ve demo hesapları README'de.
- Canlı ortam (Vercel + Render + Neon + Brevo) kurulumu, işletmesi ve sorun giderme: docs/CANLI.md. Canlı ayarları kodda: `frontend/vercel.json`, `frontend/middleware.ts`, `render.yaml`; araçlar `scripts/canli-anahtarlar.ps1` (gizli değerleri repo dışına üretir, üzerine yazmaz), `scripts/neon-yedek.ps1` (haftalık yedek). PowerShell betikleri UTF-8 BOM'lu kaydedilir (Windows PowerShell 5.1 Türkçe karakter için).

## Sonraki aşamalar için alınmış kararlar
- Okul öğrenci bilgi sistemi: öğrenci yükleme Excel/CSV ile DEĞİL, okulun verdiği API anahtarıyla web servisinden yapılacak (kullanıcı kararı, 2026-10-08). Şimdilik `MockSchoolRegistryClient`. API anahtarı ve belgeler gelince `ISchoolRegistryClient`'ın HTTP uygulaması yazılacak (`SchoolRegistry:Provider`, `BaseUrl`, `ApiKey`), retry/timeout eklenecek; okulun alan kodları `RegistryStudent`'a o sınıfta çevrilecek. Sistemin geri kalanı değişmeyecek.
- Audit log: yeni bir tablo eklenirse `AuditPolicy`'ye eklenmeli (hangi alanlar yazılmaz / maskelenir). Yeni bir kişisel veri okuma uç noktası eklenirse `IAuditLog` ile DataAccess olayı yazılmalı. Arka plan işlerinde `IAuditContext.ActAs` ile işlemi başlatan kişi verilmeli. KVKK saklama süresi (eski logların silinmesi) gerekirse tetikleyiciyi aşan ayrı bir yetkili DB rolüyle yapılmalı.
- Frontend kuralları (Aşama 5'te uygulandı, ayrıntısı docs/MIMARI.md §14): sayfa yolları e-posta bağlantılarıyla uyumlu (`/giris`, `/eposta-dogrula`, `/sifre-sifirla`, `/davet`); access token yalnızca bellekte; kişisel veri tarayıcı depolamasına, arama metni adres çubuğuna yazılmaz; güncellemelerde `version` gönderilir ve `409` kullanıcıya gösterilir; yeni ekranlar `features/<alan>`, ortak parçalar `components` altına.
- Silme (2026-10-22, kullanıcı kararı): öğrenci/danışman silme yalnızca Admin'de ve **geri alınabilir çöp kutusu** olarak yapılır (kalıcı silme yok). Öğrenci sorgularında genel filtre var; silinmiş öğrenciyi görmesi gereken yeni sorgu (tekrar kayıt kontrolü gibi) `IgnoreQueryFilters()` kullanır. Danışmanda filtre yok: yeni danışman listesi/atama sorgusu `DeletedAt == null` yazmalı. Ayrıntı docs/MIMARI.md §6.
- Log gösterimi: yeni loglanan alan veya olay ayrıntısı `AuditLabels`'a (Türkçe ad) eklenir; log ekranı ve Excel bu tek kaynağı kullanır.
- Aşama 6 kuralları: yeni ekran eklenince `e2e/tests/accessibility.spec.ts` sayfa listesine eklenir; yeni bir ZAP uyarısı ya düzeltilir ya da gerekçesiyle `security/zap-kurallar.tsv`'ye yazılır; gitleaks'e yalnızca test değerleri `.gitleaks.toml` ile izin verilir. Uçtan uca testler CI'da `docker` işinin içinde çalışır; `security.yml` işleri (gitleaks, trivy, zap) 2026-10-11'den beri zorunlu kontroldür. Test dosyalarına gerçek anahtara benzeyen değer yazılmaz (`'x'.repeat(48)` gibi açıkça sahte değer kullanılır).
- Aşama 7 barındırma kararı (kullanıcı, 2026-10-09): **Vercel (frontend) + Render (backend) + Neon (Postgres)**, ücretsiz planlar. Azure for Students (100$ kredi) değerlendirildi, sunucu yönetimi istenmediği için seçilmedi. Canlıya yalnızca demo veri konur (KVKK: sunucular yurt dışında). Yapılacaklar: Vercel→Render arkasında gerçek istemci IP'sinin doğru okunması (hız sınırı ve loglar), Render ücretsizde SMTP kısıtlı olabileceği için HTTP tabanlı e-posta servisi (Resend/Brevo), yeni JWT/şifreleme anahtarları, API dokümantasyonu kapalı. Demo hesaplar canlıda açık (kullanıcı kararı, 2026-10-11: güçlü ortak şifre, yalnızca sahte veri; okul gerçek kullanıma geçince kapatılır).
- Aşama 7: refresh cookie `SameSite=Strict`; frontend ve API aynı origin'den sunulmalı (Vercel rewrite `/api/*` → Render). Render'da `ReverseProxy__Enabled=true` + `ReverseProxy__SharedSecret` (Vercel'deki `API_PROXY_SECRET` ile aynı). Canlıda e-posta Brevo HTTP API'siyle gider (`Email__Provider=Brevo`), `App__PublicBaseUrl` Vercel adresidir. Outbox gönderimi tek API örneği varsayıyor.
- Canlı öncesi inceleme (2026-10-10) sonucu Aşama 7'ye eklendi: güvenlik başlıkları `vercel.json`'a da yazılır (nginx canlıda yok); Neon yedeği + `ENCRYPTION_KEY` yedeği; ücretsiz planlarda harcama uyarısı/limit; canlıda `REGISTRATION_EMAIL_DOMAIN`; ilk Admin girişinden sonra `SEED_ADMIN_PASSWORD` silinir. Ayrıntı docs/DURUM.md.

## İlerleme
- [x] Aşama 0: Kurulum, iskelet, Docker Compose, CI (2026-10-08)
- [x] Aşama 1: Backend temeli (`feature/auth`): domain modelleri, EF Core + migration, Identity, JWT login/refresh, roller (2026-10-08)
- [x] Aşama 2: İş kuralları (`feature/business-rules`): öğrenci kendi kaydı + onay akışı, davet/şifre sıfırlama e-postaları, öğrenci/danışman/kullanıcı/fakülte yönetimi, atama/aktarma, kurumsal altyapı (hata biçimi, rate limit, güvenlik başlıkları, outbox, CPM) (2026-10-08)
- [x] Aşama 3: Notlar + içe/dışa aktarma (`feature/notes-import-export`): danışman notları, okul sisteminden aktarım (mock), Excel/PDF dışa aktarma, okul kaydıyla karşılaştırma (2026-10-08)
- [x] Aşama 4: Audit log + admin dashboard API (`feature/audit-dashboard`): otomatik değişiklik logu, güvenlik ve veri erişim olayları, değiştirilemezlik tetikleyicisi, admin paneli istatistikleri ve log listesi (2026-10-08)
- [x] Aşama 5: Frontend ekranları (`feature/frontend`): tüm roller için ekranlar, oturum yönetimi, sözleşmeden üretilen API tipleri, 63 frontend testi (2026-10-09)
- [x] Aşama 6: Güvenlik sertleştirme + testler (`feature/hardening`): yeni görünüm, hareketsizlikte otomatik çıkış, 38 Playwright uçtan uca testi (axe + mobil dahil), gitleaks/Trivy/ZAP taramaları, k6 yük testi (2026-10-10)
- [ ] Aşama 7: Deploy (Neon + Render + Vercel)
