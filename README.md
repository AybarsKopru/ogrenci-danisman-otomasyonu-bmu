# Öğrenci Danışman Otomasyon Sistemi

Okul danışmanlarının sorumlu oldukları öğrencilerin bilgilerini güncel olarak takip edebildiği web platformu.
Roller: **Admin**, **Okul Yetkilisi**, **Danışman**, **Öğrenci**. Ayrıntılı plan için [PLAN.md](PLAN.md) dosyasına bakın.

## Teknolojiler
- **Frontend:** React + TypeScript + Vite
- **Backend:** ASP.NET Core (.NET 10), Clean Architecture, EF Core, ASP.NET Core Identity, JWT
- **Veritabanı:** PostgreSQL 17
- **Çalıştırma:** Docker Compose

## Hızlı Başlangıç (Docker)
```bash
cp .env.example .env      # ardından .env içindeki değerleri doldurun (aşağıya bakın)
docker compose up --build
```
Uygulama: http://localhost:8080 · API sağlık kontrolü: http://localhost:8080/api/health

`.env` içinde doldurulması **zorunlu** değerler:

| Değişken | Ne işe yarar | Nasıl üretilir |
|---|---|---|
| `POSTGRES_PASSWORD` | Veritabanı şifresi | Güçlü bir şifre |
| `JWT_SIGNING_KEY` | Giriş token'larını imzalar | `openssl rand -base64 48` |
| `ENCRYPTION_KEY` | TC kimlik no ve danışman notlarını şifreler | `openssl rand -base64 32` |
| `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` | İlk Admin hesabı (ilk girişte şifre değiştirilir) | En az 10 karakter, büyük/küçük harf ve rakam |

> ⚠️ `ENCRYPTION_KEY` kaybolursa şifreli alanlar bir daha okunamaz. Canlı ortamın anahtarını güvenli bir yerde yedekleyin.

### Demo verisi (yalnızca yerel deneme)
`.env` içinde `SEED_DEMO_DATA=true` ve `SEED_DEMO_PASSWORD=...` verilirse ilk açılışta örnek veriler oluşur.
Tüm demo hesaplarının şifresi `SEED_DEMO_PASSWORD`'dür:

| E-posta | Rol |
|---|---|
| `yetkili@demo.local` | Okul Yetkilisi |
| `danisman1@demo.local`, `danisman2@demo.local` | Danışman |
| `ogrenci1@demo.local` … `ogrenci3@demo.local` | Öğrenci |

## API (şu ana kadar)
| Uç nokta | Açıklama |
|---|---|
| `POST /api/auth/login` | E-posta + şifre ile giriş. Access token (15 dk) gövdede, refresh token httpOnly cookie'de döner |
| `POST /api/auth/refresh` | Cookie'deki refresh token ile yeni token alır (refresh token tek kullanımlıktır, her seferinde yenilenir) |
| `POST /api/auth/logout` | Oturumu kapatır |
| `POST /api/auth/change-password` | Şifre değiştirme (ilk girişte zorunlu) |
| `GET /api/auth/me` | Giriş yapmış kullanıcının bilgileri ve rolleri |
| `GET /api/health` | Sağlık kontrolü (veritabanı bağlantısı dahil) |

## Yerel Geliştirme (Docker'sız)
Veritabanını Docker'da, API'yi doğrudan bilgisayarda çalıştırmak için ayarlar **user-secrets** ile verilir
(bilgisayarınızda, proje dışında saklanır, GitHub'a gitmez):
```bash
docker compose up -d db                          # sadece veritabanı

cd backend
dotnet user-secrets --project src/StudentAdvisory.Api set "ConnectionStrings:Default" "Host=127.0.0.1;Port=5433;Database=student_advisory;Username=student_advisory;Password=<.env'deki POSTGRES_PASSWORD>"
dotnet user-secrets --project src/StudentAdvisory.Api set "Jwt:SigningKey" "<.env'deki JWT_SIGNING_KEY>"
dotnet user-secrets --project src/StudentAdvisory.Api set "Encryption:Key" "<.env'deki ENCRYPTION_KEY>"
dotnet run --project src/StudentAdvisory.Api     # http://localhost:5263

# Frontend (ayrı terminalde)
cd frontend
npm install
npm run dev                                       # http://localhost:5173
```

### Veritabanı şemasını değiştirmek (migration)
Domain modelinde değişiklik yaptıktan sonra:
```bash
cd backend
dotnet ef migrations add <DegisiklikAdi> -p src/StudentAdvisory.Infrastructure -s src/StudentAdvisory.Api -o Persistence/Migrations
```
Migration'lar uygulama açılırken otomatik uygulanır. (`dotnet ef` yoksa: `dotnet tool install -g dotnet-ef`)

## Testler
```bash
cd backend && dotnet test     # Docker açık olmalı: testler gerçek bir PostgreSQL container'ı başlatır
cd frontend && npm test
```

## Proje Yapısı
```
backend/
  src/StudentAdvisory.Domain          İş varlıkları (Öğrenci, Danışman, Atama, Not...), dış bağımlılık yok
  src/StudentAdvisory.Application     Arayüzler, istek/yanıt modelleri, doğrulama kuralları
  src/StudentAdvisory.Infrastructure  Veritabanı (EF Core), Identity, JWT, alan şifreleme, seed
  src/StudentAdvisory.Api             HTTP uç noktaları, yetkilendirme politikaları
  tests/StudentAdvisory.Tests         Entegrasyon ve birim testleri (xUnit + Testcontainers)
frontend/   React uygulaması
```
