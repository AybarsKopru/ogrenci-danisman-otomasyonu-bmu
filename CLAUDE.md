# Öğrenci Danışman Otomasyon Sistemi

Ayrıntılı plan, roller, veri modeli ve yol haritası: @PLAN.md
Mimari ve güvenlik kuralları (yeni kod bunlara uymalı): @docs/MIMARI.md

## İletişim
- Kullanıcıyla Türkçe konuş. Kullanıcı Claude Code'u yeni öğreniyor, adımları kısaca açıkla.
- Kullanıcı "kurumsal kalite" istiyor (güvenlik, kalite, KVKK). Plana mantıklı eklemeler yapılabilir ama her eklemeyi kullanıcıya açıkça söyle.
- Bir aşama bitince bir sonrakine kullanıcı söylemeden geçme.

## Çalışma kuralları
- Her aşama ayrı branch'te yapılır (`feature/<ad>`). Bitince testler geçmeli; PR açılır, CI yeşil olunca main'e birleştirilir.
- Commit mesajları Conventional Commits biçiminde ve Türkçe (`feat:`, `fix:`, `chore:`...).
- Gizli bilgiler yalnızca `.env` dosyasında tutulur, asla commit'lenmez.
- Yetki kontrolleri her zaman backend'de yapılır: rol politikası (Api) + kayıt bazlı kontrol (Application servisleri).
- Migration'lar yalnızca eklenir, var olanlar değiştirilmez. Paket sürümleri `backend/Directory.Packages.props` içinde; paket değişince `packages.lock.json` da commit'lenir.
- Yeni API uç noktaları: `/api/v1/...`, iş hataları `Result`/`Error` (kod + Türkçe mesaj), istekler FluentValidation ile doğrulanır, her kural testle korunur.

## Ortam notları
- Veritabanı host portu 5433 (5432'yi eski projenin `docker-db-1` container'ı kullanıyor).
- Uygulama: `docker compose up -d` → http://localhost:8080 · API dokümantasyonu: http://localhost:8080/api/docs · Gönderilen e-postalar (Mailpit): http://localhost:8025
- Backend testleri: `cd backend && dotnet test` (Docker açık olmalı, Testcontainers gerçek Postgres başlatır) · Frontend: `cd frontend && npm test`
- Git Bash'teki curl `localhost`'ta takılıyor (IPv6); komut satırından denerken `127.0.0.1` kullan.
- Bash heredoc'larında Türkçe karakter sorun çıkarabiliyor; dosyaları Write aracıyla yaz.
- API açılışta zorunlu ayarları doğrular: `.env`'de `JWT_SIGNING_KEY`, `ENCRYPTION_KEY` yoksa başlamaz. Yerel `.env`'de demo verisi ve API dokümantasyonu açık.
- Boş veritabanında ilk açılışta EF Core'un `__EFMigrationsHistory` için bir "Failed executing DbCommand" logu basması normal (migration yine uygulanır).
- Migration komutu ve demo hesapları README'de.

## Sonraki aşamalar için alınmış kararlar
- Okul öğrenci bilgi sistemi: öğrenci yükleme Excel/CSV ile DEĞİL, okulun verdiği API anahtarıyla web servisinden yapılacak (kullanıcı kararı, 2026-10-08). Şimdilik `MockSchoolRegistryClient`. API anahtarı ve belgeler gelince `ISchoolRegistryClient`'ın HTTP uygulaması yazılacak (`SchoolRegistry:Provider`, `BaseUrl`, `ApiKey`), retry/timeout eklenecek; okulun alan kodları `RegistryStudent`'a o sınıfta çevrilecek. Sistemin geri kalanı değişmeyecek.
- Aşama 4: Audit log interceptor'ı (tablo hazır). Personelin tam TC görüntülemesi, dışa aktarmalar (kim, hangi filtreyle) ve aktarımlar loglanmalı. Not konusu/içeriği ve aktarım payload'ı audit log'a YAZILMAMALI (şifreli alanlar). AuditLogs için UPDATE/DELETE'i engelleyen DB trigger'ı.
- Aşama 5: Öğrenci detayında `contact.isComplete=false` ise öğrenciye "iletişim/veli bilgilerinizi tamamlayın" uyarısı. Aktarım ekranı 202 sonrası durumu yoklamalı (Pending → Ready → Committing → Completed). Frontend sayfa yolları e-posta bağlantılarıyla uyumlu olmalı: `/giris`, `/eposta-dogrula?userId=&token=`, `/sifre-sifirla?userId=&token=`, `/davet?userId=&token=`. Tipli API istemcisi `/api/openapi/v1.json`'dan üretilebilir. Güncellemelerde `version` geri gönderilmeli, `409 concurrency.conflict` kullanıcıya gösterilmeli.
- Aşama 7: refresh cookie `SameSite=Strict`; frontend ve API aynı origin'den sunulmalı (Vercel rewrite `/api/*` → Render). Render'da `ReverseProxy__Enabled=true`. Canlıda gerçek SMTP ve `APP_PUBLIC_BASE_URL` ayarlanmalı. Outbox gönderimi tek API örneği varsayıyor.

## İlerleme
- [x] Aşama 0: Kurulum, iskelet, Docker Compose, CI (2026-10-08)
- [x] Aşama 1: Backend temeli (`feature/auth`): domain modelleri, EF Core + migration, Identity, JWT login/refresh, roller (2026-10-08)
- [x] Aşama 2: İş kuralları (`feature/business-rules`): öğrenci kendi kaydı + onay akışı, davet/şifre sıfırlama e-postaları, öğrenci/danışman/kullanıcı/fakülte yönetimi, atama/aktarma, kurumsal altyapı (hata biçimi, rate limit, güvenlik başlıkları, outbox, CPM) (2026-10-08)
- [x] Aşama 3: Notlar + içe/dışa aktarma (`feature/notes-import-export`): danışman notları, okul sisteminden aktarım (mock), Excel/PDF dışa aktarma, okul kaydıyla karşılaştırma (2026-10-08)
- [ ] Aşama 4: Audit log + admin dashboard API
- [ ] Aşama 5: Frontend ekranları
- [ ] Aşama 6: Güvenlik sertleştirme + testler
- [ ] Aşama 7: Deploy (Neon + Render + Vercel)
