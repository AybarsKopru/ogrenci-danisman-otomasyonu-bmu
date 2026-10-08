# Öğrenci Danışman Otomasyon Sistemi

Okul danışmanlarının sorumlu oldukları öğrencilerin bilgilerini güncel olarak takip edebildiği web platformu.
Roller: **Admin**, **Okul Yetkilisi**, **Danışman**, **Öğrenci**. Ayrıntılı plan için [PLAN.md](PLAN.md) dosyasına bakın.

## Teknolojiler
- **Frontend:** React + TypeScript + Vite
- **Backend:** ASP.NET Core (.NET 10), Clean Architecture
- **Veritabanı:** PostgreSQL 17
- **Çalıştırma:** Docker Compose

## Hızlı Başlangıç (Docker)
```bash
cp .env.example .env      # ardından .env içindeki şifreyi değiştirin
docker compose up --build
```
Uygulama: http://localhost:8080 · API sağlık kontrolü: http://localhost:8080/api/health

## Yerel Geliştirme (Docker'sız)
```bash
# Backend
cd backend
dotnet run --project src/StudentAdvisory.Api     # http://localhost:5263

# Frontend (ayrı terminalde)
cd frontend
npm install
npm run dev                                       # http://localhost:5173
```

## Testler
```bash
cd backend && dotnet test
cd frontend && npm test
```

## Proje Yapısı
```
backend/    .NET çözümü (Domain, Application, Infrastructure, Api + testler)
frontend/   React uygulaması
```
