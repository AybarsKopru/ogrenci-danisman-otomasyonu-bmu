# Öğrenci Danışman Otomasyon Sistemi

Ayrıntılı plan, roller, veri modeli ve yol haritası: @PLAN.md

## İletişim
- Kullanıcıyla Türkçe konuş. Kullanıcı Claude Code'u yeni öğreniyor, adımları kısaca açıkla.

## Çalışma kuralları
- Her aşama ayrı branch'te yapılır (`feature/<ad>`). Bitince testler geçmeli, main'e birleştirilip GitHub'a push edilmeli ve CI yeşil olmalı.
- Commit mesajları Conventional Commits biçiminde ve Türkçe (`feat:`, `fix:`, `chore:`...).
- Gizli bilgiler yalnızca `.env` dosyasında tutulur, asla commit'lenmez.
- Yetki kontrolleri her zaman backend'de yapılır.

## Ortam notları
- Veritabanı host portu 5433 (5432'yi eski projenin `docker-db-1` container'ı kullanıyor).
- Uygulama: `docker compose up -d` → http://localhost:8080
- Backend testleri: `cd backend && dotnet test` (Docker açık olmalı, Testcontainers gerçek Postgres başlatır) · Frontend: `cd frontend && npm test`
- Git Bash'teki curl `localhost`'ta takılıyor (IPv6); komut satırından denerken `127.0.0.1` kullan.
- API açılışta zorunlu ayarları doğrular: `.env`'de `JWT_SIGNING_KEY`, `ENCRYPTION_KEY` yoksa başlamaz. Yerel `.env`'de demo verisi açık (`SEED_DEMO_DATA=true`).
- Migration komutu ve demo hesapları README'de.

## Sonraki aşamalar için alınmış kararlar
- Aşama 2: hesap açma (Admin/Yetkili) + e-postayla şifre sıfırlama. Şifre sıfırlama token'ları DataProtection kullanır → anahtarlar DB'de saklanmalı (şu an container içinde, kalıcı değil).
- Aşama 6: login rate limit + `ForwardedHeaders` (nginx arkasında gerçek istemci IP'si için).
- Aşama 7: refresh cookie `SameSite=Strict`; frontend ve API aynı origin'den sunulmalı (Vercel rewrite `/api/*` → Render).

## İlerleme
- [x] Aşama 0: Kurulum, iskelet, Docker Compose, CI (2026-10-08)
- [x] Aşama 1: Backend temeli (`feature/auth`): domain modelleri, EF Core + migration, Identity, JWT login/refresh, roller (2026-10-08)
- [ ] Aşama 2: İş kuralları
- [ ] Aşama 3: Notlar + içe/dışa aktarma
- [ ] Aşama 4: Audit log + admin dashboard API
- [ ] Aşama 5: Frontend ekranları
- [ ] Aşama 6: Güvenlik sertleştirme + testler
- [ ] Aşama 7: Deploy (Neon + Render + Vercel)
