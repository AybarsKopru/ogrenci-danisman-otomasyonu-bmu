# Öğrenci Danışman Otomasyonu — Proje Planı

## Context
Okuldaki danışman hocalar, sorumlu oldukları öğrencilerin kayıt sırasında verdiği bilgileri güncel olarak takip edebilecekleri bir web platformu istiyor. Uygulama okulda gerçekten kullanılacak. Bu yüzden güvenlik (kişisel veri / KVKK), sağlam mimari, Docker ile taşınabilirlik, GitHub'a düzenli commit ve sonunda canlıda test etmek zorunlu. Proje klasörü: `C:\Users\aybar\Desktop\ogrenci_danisman_otomasyon_projesi` (plan 2026-10-08 tarihinde onaylandı).

## Roller ve Yetkiler
| Rol | Yapabildikleri |
|---|---|
| **Admin** | Okul Yetkilisinin yapabildiği her şey + kullanıcı hesapları (açma, pasifleştirme, şifre sıfırlama bağlantısı), fakülte/bölüm tanımları, danışman hesapları, log dashboard'u |
| **Okul Yetkilisi** | Öğrenci kayıtlarını onaylar/reddeder, öğrenci ekler (elle veya okulun öğrenci bilgi sisteminden aktararak) ve tüm bilgilerini düzeltir, akademik durumu değiştirir (aktif/kayıt dondurdu/mezun/ayrıldı), öğrenci ↔ danışman atama/aktarma yapar. Sistem ayarlarına ve kullanıcı rollerine dokunamaz |
| **Danışman** | Yalnızca şu an kendisine atanmış öğrencileri görür (TC maskeli), not alır (Aşama 3), kendi ofis/görüşme saatlerini günceller. Öğrenci bilgisini değiştiremez, öğrenci alamaz veya aktaramaz |
| **Öğrenci** | Sisteme kendisi kayıt olur, kendi bilgilerini görür ve günceller, danışmanının iletişim bilgilerini görür |

Kurallar:
- "Danışman yalnızca **şu an** kendisine atanmış öğrencileri görür" kontrolü backend'de **her istekte** yapılır (resource-based authorization). Frontend'de bir şeyi gizlemek güvenlik sayılmaz
- Danışman öğrenci alamaz veya aktaramaz. Atama/aktarma yalnızca Admin ve Okul Yetkilisi tarafından yapılır
- **Öğrenci kaydı:** Öğrenci formu kendisi doldurur (KVKK aydınlatma metnini onaylayarak) → e-posta adresini doğrular → Öğrenci İşleri kaydı onaylar (veya gerekçeyle reddeder; öğrenci düzeltip tekrar gönderir) → danışman atanır. İstenirse yalnızca okul e-posta alan adıyla kayıt kabul edilir
- **Öğrenci güncellemeleri:** İletişim, adres ve veli bilgilerini her zaman günceller. Kimlik (ad, soyad, TC, doğum bilgileri) ve okul bilgilerini (numara, bölüm, sınıf) yalnızca kayıt onaylanana kadar değiştirebilir; onaydan sonra bunları yalnızca Öğrenci İşleri değiştirir
- **Personel hesapları** (Admin, Okul Yetkilisi, Danışman) Admin tarafından açılır; kişiye şifresini kendisinin belirleyeceği bir davet bağlantısı e-postalanır (şifre kimseye gösterilmez). İlk Admin hesabı `.env`'den oluşur ve ilk girişte şifre değiştirilir
- Giriş: e-posta + şifre. Şifre sıfırlama e-postayla yapılır. Hesap pasifleştirilince veya şifre değişince açık oturumlar anında kapanır

## Özellikler (ilk sürüm)
- Öğrenci ekleme: tek tek formla veya **okulun öğrenci bilgi sisteminden aktarım** (okulun verdiği API anahtarıyla web servisi üzerinden; önce önizleme ve hata raporu gösterilir, Öğrenci İşleri onaylayınca uygulanır). API anahtarı gelene kadar deneme verisi (mock) kullanılır
- Öğrencinin kendi yaptığı kayıt, onaylanmadan önce okul sistemindeki kayıtla karşılaştırılabilir
- Öğrenci bilgisi güncelleme: Admin/Yetkili tüm alanları, öğrenci yukarıdaki kurallara göre kendi alanlarını günceller; danışman yalnızca görüntüler
- **Danışman notları / görüşme notları:** Danışman her öğrenci için ayrı notlar tutar (tür: yüz yüze / çevrim içi / telefon / e-posta görüşmesi veya genel not, görüşme tarihi, konu, içerik). Notu yalnızca yazan danışman düzenler/siler; silinen not iz olarak saklanır
  - Notlar öğrenciye bağlıdır. Öğrenci aktarılınca notlar da **yeni danışmana geçer**, eski danışman artık göremez
  - Notları yalnızca öğrencinin **o anki danışmanı** okur. Öğrenci kendi hakkındaki notları göremez. Admin not içeriğini okuyamaz, sadece log'da "not eklendi" kaydını görür
- **Dışa aktarma:** Danışman kendi öğrenci listesini Excel (ClosedXML) ve PDF (QuestPDF) olarak indirebilir. Admin/Yetkili tüm listeyi (filtreli) indirebilir. KVKK: dosyalara TC ve veli bilgisi yazılmaz, her dosyada KVKK uyarısı bulunur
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
- **Docker:** `docker-compose.yml` → `db` (postgres), `api` (.NET), `web` (React build + nginx), `mailpit` (yerel test e-posta sunucusu)
- **E-posta:** SMTP (MailKit) + outbox: e-postalar işlemle aynı veritabanı işleminde kuyruğa yazılır, arka planda gönderilir, hata olursa yeniden denenir
- **Test:** Backend'de xUnit + Testcontainers (gerçek Postgres ile entegrasyon testi), frontend'de Vitest, uçtan uca test için Playwright

## Güvenlik Önlemleri
- HTTPS, sıkı CORS (yalnızca frontend adresi), güvenlik header'ları (CSP, HSTS, X-Frame-Options)
- Login uç noktasında rate limiting, art arda yanlış şifrede hesap kilitleme
- Hassas alanlar (TC kimlik no vb.) veritabanında şifreli saklanır
- Tüm girdiler doğrulanır. SQL injection'a karşı yalnızca EF Core parametreli sorgular kullanılır
- Gizli bilgiler (connection string, JWT anahtarı) koda yazılmaz: `.env` dosyasında tutulur (`.gitignore`'da), repoda sadece `.env.example` olur
- Her değişiklik audit log'a düşer. Loglar silinemez, yalnızca okunabilir
- KVKK: gereğinden fazla veri tutulmaz, erişim rol ile sınırlandırılır

## Veri Modeli
- `Users` (Identity): e-posta, şifre hash, rol, ad soyad, aktif/pasif, son giriş zamanı
- `Faculties` → `Departments`: fakülte ve bölümler (bölüm kodu ile, pasifleştirilebilir)
- `Students`:
  - Kimlik: ad, soyad, TC (şifreli + arama özeti), doğum tarihi, doğum yeri, cinsiyet, uyruk
  - İletişim: cep telefonu (+90 biçiminde), e-posta, il, ilçe, açık adres, posta kodu
  - Okul: öğrenci no, bölüm, sınıf (0 = hazırlık), kayıt tarihi, akademik durum (aktif / kayıt dondurdu / mezun / ayrıldı)
  - Kayıt süreci: onay durumu, gönderilme/inceleme zamanı, inceleyen, ret gerekçesi; KVKK onay sürümü ve zamanı
- `StudentGuardians`: öğrenci başına 1-4 veli / yakın: yakınlık (anne, baba, vasi...), ad soyad, telefon, e-posta, acil durum kişisi mi
- `Advisors`: UserId, kurumsal e-posta, akademik unvan (Prof. Dr., Doç. Dr., Dr. Öğr. Üyesi...), ad, soyad, bölüm, ofis telefonu, ofis yeri, görüşme saatleri
- `OutboxEmails`: gönderilecek e-postalar (içerik şifreli, gönderilince silinir)
- `StudentImports` / `StudentImportRows`: okul sisteminden yapılan aktarımlar; kim istedi/onayladı, her satırın işlemi ve sonucu. Okuldan gelen ham veri (TC içerir) şifreli tutulur ve aktarım bitince silinir
- KVKK gereği bilinçli olarak **tutulmayan** veriler: sağlık bilgisi, kan grubu, engel durumu, din, anne/baba adı (veli kaydı yeterli)
- `AdvisorAssignments`: StudentId, AdvisorId, başlangıç tarihi, bitiş tarihi, AssignedBy, gerekçe. **Aktarma geçmişi buradan izlenir.** Bir öğrencinin aynı anda yalnızca bir aktif kaydı olabilir
- `AdvisorNotes`: StudentId, AuthorAdvisorId, tür, görüşme tarihi, konu ve içerik (ikisi de şifreli), silindi bilgisi, oluşturulma/güncellenme zamanı. Erişim: öğrencinin aktif danışmanı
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
2. **İş kuralları:** Öğrencinin kendi kaydı (e-posta doğrulama + onay akışı), personel hesapları (davet bağlantısı), e-postayla şifre sıfırlama, öğrenci/danışman/fakülte/bölüm yönetimi, atama ve aktarma (Admin + Okul Yetkilisi), danışmanın sadece kendi öğrencisini görmesi, öğrencinin kendi bilgilerini güncellemesi
3. **Notlar + içe/dışa aktarma:** danışman notları (aktarmayla birlikte taşınır), okul öğrenci bilgi sisteminden aktarım (şimdilik deneme verisi), Excel/PDF dışa aktarma
4. **Audit log + Admin dashboard API'si:** otomatik ve değiştirilemez log (veri değişiklikleri, güvenlik olayları, kişisel veri erişimi), istatistikler, log listesi (filtreleme ve sayfalama)
5. **Frontend:** Login + ilk girişte şifre değiştirme, rol bazlı menü, öğrenci listesi/detay/düzenleme, not ekranı, aktarma ekranı, toplu yükleme ekranı, admin dashboard
6. **Güvenlik sertleştirme + testler:** Playwright E2E testleri, güvenlik taraması, yük testi (güvenlik başlıkları ve rate limit Aşama 2'de eklendi)
7. **Deploy:** Neon + Render + Vercel, canlı test

## Doğrulama
- `docker compose up` ile servisler ayağa kalkar ve uygulamaya `http://localhost:8080` adresinden girilir
- Her rol için test kullanıcısıyla (seed data) giriş yapılıp yetki sınırları denenir. Örneğin danışman başka danışmanın öğrencisine URL ile erişmeye çalışınca 403 almalı
- `dotnet test` ve `npm test` geçmeli, GitHub Actions yeşil olmalı
- Aktarma yapıldığında audit log ve atama geçmişi kontrol edilir
- Aktarmadan sonra: yeni danışman öğrenciyi ve notlarını görür, eski danışman ikisine de erişemez (403)
- Öğrenci, izin verilmeyen bir alanı (ör. TC no) güncellemeye çalışınca istek reddedilir
