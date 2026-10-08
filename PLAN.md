# Öğrenci Danışman Otomasyonu — Proje Planı

## Context
Okuldaki danışman hocalar, sorumlu oldukları öğrencilerin kayıt sırasında verdiği bilgileri güncel olarak takip edebilecekleri bir web platformu istiyor. Uygulama okulda gerçekten kullanılacak. Bu yüzden güvenlik (kişisel veri / KVKK), sağlam mimari, Docker ile taşınabilirlik, GitHub'a düzenli commit ve sonunda canlıda test etmek zorunlu. Proje klasörü: `C:\Users\aybar\Desktop\ogrenci_danisman_otomasyon_projesi` (plan 2026-10-08 tarihinde onaylandı).

## Roller ve Yetkiler
| Rol | Yapabildikleri |
|---|---|
| **Admin** | Tüm kullanıcıları yönetir, öğrenci ↔ danışman atama/aktarma yapar, log dashboard'unu görür |
| **Danışman** | Yalnızca kendisine atanmış öğrencileri görür ve bilgilerini günceller. Öğrenci alamaz veya aktaramaz |
| **Öğrenci** | Kendi bilgilerini ve danışmanını görür |
| **Okul Yetkilisi** | Öğrenci ekler (elle veya Excel/CSV), öğrenci ↔ danışman atama/aktarma yapar. Sistem ayarlarına ve kullanıcı rollerine dokunamaz |

Kurallar:
- "Danışman yalnızca **şu an** kendisine atanmış öğrencileri görür" kontrolü backend'de **her istekte** yapılır (resource-based authorization). Frontend'de bir şeyi gizlemek güvenlik sayılmaz
- Danışman öğrenci alamaz veya aktaramaz. Atama/aktarma yalnızca Admin ve Okul Yetkilisi tarafından yapılır
- Öğrenci yalnızca sınırlı alanları kendisi güncelleyebilir (telefon, adres, iletişim e-postası). Kimlik ve okul bilgilerini değiştiremez
- Giriş: e-posta + şifre. Hesapları Admin/Yetkili oluşturur, kullanıcı ilk girişte şifresini değiştirmek zorundadır. Şifre sıfırlama e-postayla yapılır

## Özellikler (ilk sürüm)
- Öğrenci ekleme: tek tek formla veya **Excel/CSV toplu yükleme** (önce önizleme ve hata raporu gösterilir, sonra kaydedilir)
- Öğrenci bilgisi güncelleme: Admin/Yetkili tüm alanları, danışman kendi öğrencisinin alanlarını, öğrenci kendi sınırlı alanlarını günceller
- **Danışman notları / görüşme notları:** Danışman her öğrenci için ayrı notlar tutar (tarih, tür: görüşme/genel, içerik)
  - Notlar öğrenciye bağlıdır. Öğrenci aktarılınca notlar da **yeni danışmana geçer**, eski danışman artık göremez
  - Notları yalnızca öğrencinin **o anki danışmanı** okur. Öğrenci kendi hakkındaki notları göremez. Admin not içeriğini okuyamaz, sadece log'da "not eklendi" kaydını görür
- **Dışa aktarma:** Danışman kendi öğrenci listesini Excel (ClosedXML) ve PDF (QuestPDF) olarak indirebilir. Admin/Yetkili tüm listeyi indirebilir
- Admin dashboard: kullanıcı/öğrenci/danışman sayıları, son aktarmalar, audit log listesi (filtre ve sayfalama)

## Teknoloji Seçimi
- **Frontend:** React + TypeScript + Vite, React Router, TanStack Query (API çağrıları), React Hook Form + Zod (form doğrulama), UI için MUI (hazır, kurumsal ve sade bileşenler)
- **Backend:** ASP.NET Core Web API (.NET 10 LTS), Clean Architecture katmanları: `Domain`, `Application`, `Infrastructure`, `Api`
  - EF Core + Npgsql (ORM, migration'lar)
  - ASP.NET Core Identity (şifre hash, hesap kilitleme) + JWT access token (kısa ömürlü, ~15 dk) + refresh token (httpOnly, Secure cookie)
  - FluentValidation, Serilog (uygulama logları)
  - Audit log: EF Core `SaveChanges` interceptor'ı her değişikliği otomatik olarak `AuditLogs` tablosuna yazar (kim, ne zaman, hangi kayıt, eski/yeni değer, IP)
- **Veritabanı:** **PostgreSQL 17**
  - Geliştirme: Docker container içinde, bilgisayarına ayrıca bir şey kurman gerekmez
  - Canlı: Neon veya Supabase (yalnızca Postgres sunucusu olarak kullanılır, uygulama kodu değişmez)
  - Firebase seçilmedi: NoSQL olduğu için ilişkisel veriye (öğrenci–danışman–atama geçmişi) ve .NET'e uygun değil
- **Docker:** `docker-compose.yml` → `db` (postgres), `api` (.NET), `web` (React build + nginx). İsteğe bağlı `pgadmin`
- **Test:** Backend'de xUnit + Testcontainers (gerçek Postgres ile entegrasyon testi), frontend'de Vitest, uçtan uca test için Playwright

## Güvenlik Önlemleri
- HTTPS, sıkı CORS (yalnızca frontend adresi), güvenlik header'ları (CSP, HSTS, X-Frame-Options)
- Login uç noktasında rate limiting, art arda yanlış şifrede hesap kilitleme
- Hassas alanlar (TC kimlik no vb.) veritabanında şifreli saklanır
- Tüm girdiler doğrulanır. SQL injection'a karşı yalnızca EF Core parametreli sorgular kullanılır
- Gizli bilgiler (connection string, JWT anahtarı) koda yazılmaz: `.env` dosyasında tutulur (`.gitignore`'da), repoda sadece `.env.example` olur
- Her değişiklik audit log'a düşer. Loglar silinemez, yalnızca okunabilir
- KVKK: gereğinden fazla veri tutulmaz, erişim rol ile sınırlandırılır

## Veri Modeli (ilk sürüm)
- `Users` (Identity): e-posta, şifre hash, rol
- `Departments`: bölümler
- `Students`: UserId, öğrenci no, ad, soyad, TC (şifreli), doğum tarihi, telefon, adres, veli bilgileri, bölüm, sınıf, kayıt tarihi
- `Advisors`: UserId, unvan, bölüm
- `AdvisorAssignments`: StudentId, AdvisorId, başlangıç tarihi, bitiş tarihi, AssignedBy, gerekçe. **Aktarma geçmişi buradan izlenir.** Bir öğrencinin aynı anda yalnızca bir aktif kaydı olabilir
- `AdvisorNotes`: StudentId, AuthorAdvisorId, tür (görüşme/genel), görüşme tarihi, içerik (şifreli), oluşturulma/güncellenme zamanı. Erişim: öğrencinin aktif danışmanı
- `AuditLogs`: UserId, işlem, tablo, kayıt id, eski/yeni değer (JSON), IP, zaman

## Klasör Yapısı
```
ogrenci_danisman_otomasyon_projesi/
├─ backend/   (src/Domain, Application, Infrastructure, Api + tests/)
├─ frontend/  (React + Vite)
├─ docker-compose.yml
├─ .env.example
├─ .github/workflows/ci.yml   (her push'ta build + test)
├─ PLAN.md
└─ README.md
```

## Git / GitHub Akışı
- `main` her zaman çalışır durumda kalır. Her özellik ayrı bir branch'te yapılır (`feature/auth` gibi), bitince main'e birleştirilir ve push edilir
- Commit mesajlarında Conventional Commits kullanılır (`feat:`, `fix:`, `docs:`...)
- GitHub Actions her push'ta backend ve frontend'i derleyip testleri çalıştırır

## Canlıya Alma (proje sonunda)
**Önemli:** Vercel yalnızca frontend (React) barındırır. Docker container'ı veya .NET backend'i **çalıştırmaz**. Bu yüzden:
- Frontend → **Vercel**
- Backend container'ı → **Render** veya **Railway** (Docker imajını doğrudan çalıştırır, ücretsiz/ucuz planları var)
- Veritabanı → **Neon** (Postgres)

## Yol Haritası
0. **Kurulum:** Docker Desktop, .NET SDK, Node.js, Git. GitHub reposu, klasör yapısı, docker-compose, CI
1. **Backend temeli:** Domain modelleri, EF Core + migration, Identity, JWT login/refresh, rol yetkilendirme
2. **İş kuralları:** Kullanıcı hesabı açma ve e-postayla şifre sıfırlama, öğrenci/danışman CRUD, atama ve aktarma (Admin + Okul Yetkilisi), danışmanın sadece kendi öğrencisini görmesi, öğrencinin sınırlı alan güncellemesi
3. **Notlar + içe/dışa aktarma:** danışman notları (aktarmayla birlikte taşınır), Excel/CSV içe aktarma, Excel/PDF dışa aktarma
4. **Audit log + Admin dashboard API'si:** istatistikler, log listesi (filtreleme ve sayfalama)
5. **Frontend:** Login + ilk girişte şifre değiştirme, rol bazlı menü, öğrenci listesi/detay/düzenleme, not ekranı, aktarma ekranı, toplu yükleme ekranı, admin dashboard
6. **Güvenlik sertleştirme + testler:** entegrasyon ve E2E testleri, güvenlik header'ları, rate limit
7. **Deploy:** Neon + Render + Vercel, canlı test

## Doğrulama
- `docker compose up` ile üç servis ayağa kalkar ve uygulamaya `http://localhost` adresinden girilir
- Her rol için test kullanıcısıyla (seed data) giriş yapılıp yetki sınırları denenir. Örneğin danışman başka danışmanın öğrencisine URL ile erişmeye çalışınca 403 almalı
- `dotnet test` ve `npm test` geçmeli, GitHub Actions yeşil olmalı
- Aktarma yapıldığında audit log ve atama geçmişi kontrol edilir
- Aktarmadan sonra: yeni danışman öğrenciyi ve notlarını görür, eski danışman ikisine de erişemez (403)
- Öğrenci, izin verilmeyen bir alanı (ör. TC no) güncellemeye çalışınca istek reddedilir
