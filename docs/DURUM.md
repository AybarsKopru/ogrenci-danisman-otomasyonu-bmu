# Güncel Durum ve Oturum Devri

> Her çalışma oturumunun sonunda güncellenir. Yeni oturumda "nerede kalmıştık?" sorusunun cevabı buradadır.
> Son güncelleme: 2026-10-08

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
| 4 Audit log + panel | #15 | Otomatik ve değiştirilemez log (DB tetikleyicisi); güvenlik ve kişisel veri erişim olayları; TC maskeli, not içeriği `[gizli]`; `GET /api/v1/admin/dashboard`, `GET /api/v1/admin/audit-logs`. 187 backend testi |

Ek olarak GitHub'da `main` korumalı: yalnızca PR ile ve 3 yeşil kontrolle değişiklik girer.

## Sıradaki iş: Aşama 5 — Frontend (kullanıcı komutu bekleniyor)
- Branch: `feature/frontend`. Teknolojiler: React + TS + Vite, MUI, TanStack Query, React Hook Form + Zod.
- CLAUDE.md'deki "Aşama 5" kararlarına uyulacak:
  - Sayfa yolları: `/giris`, `/eposta-dogrula`, `/sifre-sifirla`, `/davet`.
  - Güncellemede `version` gönderilecek; `409 concurrency.conflict` kullanıcıya gösterilecek.
  - Aktarım ekranı durumu yoklayacak.
  - İletişim bilgisi eksikse kullanıcıya uyarı gösterilecek.
- Ekranlar:
  - Giriş ve ilk girişte şifre değiştirme.
  - Kayıt, e-posta doğrulama, şifre sıfırlama, davet kabulü.
  - Rol bazlı menü.
  - Öğrenci listesi, detay ve düzenleme; onay/ret.
  - Notlar.
  - Danışman atama/aktarma.
  - Okul sisteminden aktarım.
  - Excel/PDF indirme.
  - Kullanıcı, fakülte ve bölüm yönetimi.
  - Danışman profili.
  - Admin paneli ve log listesi.
- Sonra Aşama 6 (Playwright E2E, güvenlik taraması, yük testi) ve Aşama 7 (Neon + Render + Vercel).

## Bekleyen konular
- **Dependabot PR'ları:** Yaklaşık 10 tane açık. Kullanıcıyla birlikte incelenecek, kullanıcı onayı olmadan merge edilmeyecek.
- **Okulun gerçek API'si:** Anahtar ve belgeler bekleniyor. Gelince `ISchoolRegistryClient` için HTTP uygulaması yazılacak.
- **KVKK log saklama süresi:** Okulla karar verilecek. Şu an loglar silinmiyor.
- **Yerel demo Admin hesabı:** Test sırasında ilk girişte şifre değiştirme adımı geçildi, şifre `.env`'deki değere geri alındı. O ekranı görmek için `docker compose down -v` ile veritabanı sıfırlanmalı. Bu işlem demo verisini yeniden oluşturur.

## Çalışma şekli (kullanıcı tercihleri)
- Türkçe ve basit anlat; kullanıcı Claude Code'u yeni öğreniyor.
- Her aşama sonunda neyin neden yapıldığını, nasıl denendiğini ve sıradaki adımı **detaylı ama teknik olmayan** bir dille anlat.
- Plana yapılan her ekleme açıkça söylenmeli.
- Kullanıcı komut vermeden sonraki aşamaya geçme.
- Akış: branch → testler → PR → CI yeşil → merge → main CI kontrolü. Commit mesajları Türkçe Conventional Commits olmalı.

## Pratik notlar
- API değişince `docker compose up -d --build api` ile yeniden derle.
- Elle deneme yaparken giriş hız sınırı geçerli: dakikada 10 istek.
- Python deneme betiklerinde token'ı `token=` adlı parametreyle ver. Geçen oturumdaki sahte 401 hatası bu yüzdendi.
- Geçici betikler scratchpad'de tutulur, repoya girmez.
