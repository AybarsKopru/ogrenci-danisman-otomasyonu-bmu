# Güncel Durum ve Oturum Devri

> Her çalışma oturumunun sonunda güncellenir. Yeni oturumda "nerede kalmıştık?" sorusunun cevabı buradadır.
> Son güncelleme: 2026-10-09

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

Ek olarak GitHub'da `main` korumalı: yalnızca PR ile ve 3 yeşil kontrolle değişiklik girer.

## Sıradaki iş: Aşama 6 — Güvenlik sertleştirme + testler (kullanıcı komutu bekleniyor)
- PLAN.md: Playwright uçtan uca testleri, güvenlik taraması, yük testi.
- Önerilen kapsam (kullanıcıyla netleştirilecek, CLAUDE.md'de de yazılı):
  - Playwright: giriş/çıkış, kayıt → e-posta doğrulama (Mailpit) → onay → danışman atama, aktarma sonrası eski danışmanın 403 alması, öğrencinin TC değiştirememesi.
  - Ortak bilgisayarlar için hareketsizlikte otomatik çıkış (ör. 30 dk).
  - Mobil görünümün tarayıcıda kontrolü (ekranlar duyarlı yazıldı ama dar ekranda gözle bakılmadı).
  - Erişilebilirlik taraması (axe), bağımlılık/güvenlik taraması (ör. OWASP ZAP), yük testi (k6).
- Sonra Aşama 7: Neon + Render + Vercel.

## Bekleyen konular
- **Dependabot PR'ları:** Yaklaşık 10 tane açık. Kullanıcıyla birlikte incelenecek, kullanıcı onayı olmadan merge edilmeyecek.
  Frontend için gruplama eklendi (MUI, React, form, test paketleri tek PR'da gelir). React Router 8 ve TypeScript 7 gibi büyük sürümler ayrıca değerlendirilmeli.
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
