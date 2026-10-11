# Canlı Ortam: Kurulum ve İşletme Rehberi

Bu belge sistemin internette (canlıda) nasıl çalıştığını, ilk kurulumun adım adım nasıl yapıldığını ve sonrasında nelere
dikkat edileceğini anlatır. Mimari kurallar için [MIMARI.md](MIMARI.md), güvenlik testleri için [GUVENLIK_TESTLERI.md](GUVENLIK_TESTLERI.md).

## 1. Genel bakış

```
Kullanıcının tarayıcısı
   │ https://<proje>.vercel.app   (sayfalar + /api/* aynı adresten: refresh cookie çalışır, CORS gerekmez)
   ▼
Vercel  ── sayfalar (React) + güvenlik başlıkları (frontend/vercel.json)
   │       /api/* → ara kod (frontend/middleware.ts, Frankfurt): gizli anahtar + gerçek kullanıcı IP'si eklenir
   ▼
Render  ── API (Docker, backend/Dockerfile, Frankfurt). Gizli anahtarı olmayan istekleri reddeder
   │                    └── https ──► Brevo (e-posta gönderimi, HTTP API)
   ▼ TLS (sertifika tam doğrulanır)
Neon    ── PostgreSQL 17 (Frankfurt)
```

| Parça | Servis (ücretsiz plan) | Ayar dosyası |
|---|---|---|
| Frontend + `/api` yönlendirmesi | Vercel Hobby | `frontend/vercel.json`, `frontend/middleware.ts` |
| API | Render Free (Docker) | `render.yaml` |
| Veritabanı | Neon Free | — (bağlantı adresi Render'da) |
| E-posta | Brevo Free (günde 300 e-posta) | — (API anahtarı Render'da) |

**Alınmış kararlar** (CLAUDE.md, DURUM.md):
- **Sıfır maliyet.** Hiçbir servise kredi kartı girilmez. Bir ekran kart isterse durulur, başka yol aranır. Ücretsiz sınır aşılırsa
  servisler ücret almaz, durur. Kendi alan adı alınmaz (`*.vercel.app`).
- **Canlıda yalnızca demo (sahte) veri.** Sunucular yurt dışında (KVKK). Okul gerçek kullanıma geçmeden barındırma yeniden değerlendirilir.
- **Gizli değerler** yalnızca servis panellerinde ve bilgisayardaki anahtar dosyasında durur. Sohbete, GitHub'a, e-postaya yazılmaz.

### Neden böyle?
- **Aynı adres:** Refresh token cookie'si `SameSite=Strict`'tir. Frontend ve API farklı adreslerde olsaydı tarayıcı cookie'yi göndermezdi.
  Bu yüzden Vercel `/api/*` isteklerini Render'a iletir (yerelde nginx'in yaptığı iş).
- **Gizli anahtar:** Render adresi (`*.onrender.com`) internete açıktır. Ara kod her isteğe yalnızca Vercel ve Render'ın bildiği bir anahtar ekler;
  API anahtarsız isteği `403 proxy.direct_access_denied` ile reddeder. Saldırgan Vercel'i atlayıp sahte IP başlığı gönderemez.
- **Gerçek IP:** Vercel'in arkasında API, Vercel'in IP'sini görür; bütün okul tek "hız sınırı kovasına" düşerdi. Ara kod Vercel'in doğruladığı
  kullanıcı IP'sini (`x-real-ip`, Vercel istemcinin gönderdiği değeri ezer) ayrı bir başlıkla iletir. Hız sınırı ve loglar bunu kullanır.
- **Brevo:** Render'ın ücretsiz planı SMTP portlarını (25/465/587) engeller. E-postalar HTTP API'siyle gönderilir; outbox ve yeniden deneme aynıdır.
- **Frankfurt:** Üç servis aynı bölgede: her istek kıta değiştirmez. Vercel'in ara kodu da Frankfurt'ta çalışır (`"regions": ["fra1"]`;
  varsayılan bölge ABD olduğundan her API isteği Atlantik'i iki kez geçerdi).

## 2. Kurulum (ilk kez)

Sıra önemlidir: Render ilk açılışta Vercel adresini, Vercel de Render adresini ister. Önce adlar seçilir, sonra ikisi kurulur.

### 2.1 Gizli değerleri üret
Proje klasöründe:
```powershell
powershell -ExecutionPolicy Bypass -File scripts\canli-anahtarlar.ps1
```
`Belgeler\ogrenci-danisman-canli-anahtarlar.txt` oluşur (değerler ekrana yazılmaz, dosya varsa üzerine yazılmaz):
`Jwt__SigningKey`, `Encryption__Key`, `ReverseProxy__SharedSecret`, `Seed__AdminPassword`, `Seed__DemoPassword`.

> ⚠️ **`Encryption__Key`'i hemen ikinci bir güvenli yere yedekleyin** (şifre yöneticisi veya şifreli USB). Kaybolursa veritabanındaki
> TC kimlik numaraları ve danışman notları **bir daha okunamaz**; veritabanı yedeği de işe yaramaz.

### 2.2 Adları seç
- Vercel adresi: `https://<proje-adı>.vercel.app` (ör. `ogrenci-danisman`). Tarayıcıda açınca "DEPLOYMENT_NOT_FOUND" görünüyorsa ad boştur.
- Render adresi: `https://<servis-adı>.onrender.com`. `render.yaml`'daki ad `ogrenci-danisman-api`; doluysa Render sonuna ek koyar,
  kurulumdan sonra gerçek adres Render panelinde görünür.

### 2.3 Neon (veritabanı)
1. https://neon.com → GitHub ile kaydol (kart istemez).
2. **Create project:** Postgres **17**, bölge **AWS Europe Central 1 (Frankfurt)**.
3. **Compute:** en küçük boyutta (0.25 CU) kalması yeterli; otomatik büyütmenin üst sınırını da düşük tutun (ücretsiz süre daha geç biter).
4. **Connect** ekranında **"Connection pooling" kapalı** (doğrudan bağlantı) adresi alın. Havuzlu (PgBouncer) adres, oturum düzeyindeki
   işlemlerde (ör. açılıştaki migration) sorun çıkarabilir. Tek API örneği ve Npgsql'in kendi bağlantı havuzu olduğu için ek havuza gerek yoktur.
5. Adresi Npgsql biçimine çevirin (`postgresql://KULLANICI:SIFRE@HOST/VERITABANI?...` parçalarından):
   ```
   Host=HOST;Database=VERITABANI;Username=KULLANICI;Password=SIFRE;SSL Mode=VerifyFull;Channel Binding=Require;GSS Encryption Mode=Disable;Maximum Pool Size=20
   ```
   - `SSL Mode=VerifyFull`: bağlantı şifreli **ve** sunucu sertifikası adıyla birlikte doğrulanır (araya giren sahte sunucuya bağlanılmaz).
     Plandaki `Require` yalnızca şifreler, sertifikayı doğrulamaz; bu yüzden daha sıkı olan seçildi.
   - `Channel Binding=Require`: şifre doğrulaması bağlantıya bağlanır (ek MITM koruması).
6. **Geri yükleme süresi:** Ücretsiz planda veritabanı yalnızca son **6 saate** geri döndürülebilir (Neon panelinde kontrol edin).
   Daha eski hatalar için haftalık yerel yedek alınır (§4.3).

### 2.4 Brevo (e-posta)
1. Gönderici olarak kullanılacak **ayrı bir Gmail hesabı** açın (kişisel e-postanız değil).
2. https://www.brevo.com → ücretsiz hesap (kart istemez).
3. **Senders, Domains & Dedicated IPs → Senders → Add a sender:** ad "Öğrenci Danışman Sistemi", e-posta yeni Gmail adresi. Gelen kodla doğrulayın.
4. **SMTP & API → API keys → Generate a new API key** (ad: `render-canli`). Anahtar yalnızca bir kez gösterilir: anahtar dosyasına ekleyin.
5. **Yetkili IP'ler:** Brevo, tanımadığı IP'lerden gelen API isteklerini engeller (`401 ... unrecognised IP address`). Render kurulduktan sonra
   Render → servis → **Connect → Outbound** sekmesindeki IP adreslerini Brevo → **Settings → Security → Authorised IPs** listesine ekleyin.
   Engeli tamamen kapatmak yerine bu yol seçildi: API anahtarı sızsa bile başka yerden kullanılamaz.

Bilinen sınırlamalar (alan adı olmadığı için, demo için kabul edildi):
- E-postalar spam klasörüne düşebilir. Gmail gibi ücretsiz bir adres alan adı doğrulaması (DKIM/DMARC) yapamaz; Brevo gönderen adresini kendi
  adresiyle değiştirebilir.
- Ücretsiz planda **bağlantı takibi kapatılamaz:** e-postadaki bağlantılar (doğrulama, şifre sıfırlama, davet) Brevo'nun yönlendirme adresinden
  geçer. Brevo e-posta içeriğini zaten görür; ek bir sızıntı değildir ama gerçek kullanımda okulun kendi e-posta sunucusu önerilir.
- `*@demo.local` gibi var olamayan adreslere hiç gönderim yapılmaz (geri dönen e-postalar Brevo hesabının itibarını düşürür).

### 2.5 Render (API)
1. https://render.com → GitHub ile kaydol (kart istemez). GitHub erişiminde yalnızca bu repoya izin verin.
2. **New → Blueprint** → repoyu seçin. `render.yaml` okunur ve `sync: false` olan değerler sorulur:

   | Değişken | Değer |
   |---|---|
   | `ConnectionStrings__Default` | §2.3'teki Npgsql adresi |
   | `Jwt__SigningKey`, `Encryption__Key`, `ReverseProxy__SharedSecret` | Anahtar dosyasından |
   | `App__PublicBaseUrl` | `https://<proje-adı>.vercel.app` (sonunda `/` yok) |
   | `Email__Brevo__ApiKey` | Brevo API anahtarı |
   | `Email__FromAddress` | Brevo'da doğrulanan Gmail adresi |
   | `Registration__AllowedEmailDomains__0` | Okul öğrenci e-posta alan adı (ör. `ogr.okul.edu.tr`); boş bırakılırsa her adres kayıt olabilir |
   | `Seed__AdminEmail` | İlk Admin'in e-postası |
   | `Seed__AdminPassword`, `Seed__DemoPassword` | Anahtar dosyasından |

3. **Apply.** İlk derleme 5-10 dk sürer. Loglarda `Now listening on: http://[::]:8080` görünmelidir.
   Eksik/hatalı bir ayar varsa uygulama hiç başlamaz ve log hangi ayar olduğunu söyler (ör. `ReverseProxy:SharedSecret en az 32 karakter olmalı`).
4. Kontrol: `https://<servis>.onrender.com/api/health/live` → `Healthy`; `https://<servis>.onrender.com/api/v1/faculties` → **403**
   (doğrudan erişim reddi: olması gereken bu).
5. Blueprint ekranı kart isterse durun. Aynı ayarlarla elle kurulabilir: **New → Web Service** → repo → Language: Docker,
   Dockerfile Path `backend/Dockerfile`, Docker Build Context `backend`, Region Frankfurt, Instance Free, Health Check Path `/api/health/live`,
   Auto-Deploy "After CI checks pass" ve `render.yaml`'daki tüm ortam değişkenleri.

`render.yaml`'daki önemli seçimler:
- `healthCheckPath: /api/health/live`: veritabanına dokunmaz. `/api/health` kullanılsaydı Render'ın sürekli kontrolü Neon'u hiç uyutmaz,
  aylık ücretsiz süre erken biterdi.
- `autoDeployTrigger: checksPass`: yalnızca GitHub'daki kontroller (CI + güvenlik taraması) yeşilse yayınlanır.
- `buildFilter`: yalnızca `backend/` (testler hariç) değişince yeniden derlenir.

### 2.6 Vercel (frontend)
1. https://vercel.com → GitHub ile kaydol, **Hobby** plan (kart istemez).
2. **Add New → Project → Import** bu repo. **Root Directory: `frontend`**. Proje adı: §2.2'de seçilen ad. Diğer ayarlar `vercel.json`'dan gelir.
3. Ortam değişkenlerini import ekranında **eklemeyin** (orada eklenen değişken tüm ortamlara gider). Önce **Deploy**, sonra
   **Settings → Environment Variables**, yalnızca **Production** işaretli:

   | Değişken | Değer |
   |---|---|
   | `API_ORIGIN` | `https://<servis>.onrender.com` (sonunda `/` yok) |
   | `API_PROXY_SECRET` | Render'daki `ReverseProxy__SharedSecret` ile **aynı** değer |

   Değişkenler yalnızca Production'da olduğu için Dependabot PR'larının önizleme sürümleri anahtarı göremez; önizlemelerde `/api` 503 döner.
4. **Deployments → son sürüm → Redeploy** (Vercel ortam değişkenlerini yalnızca yeni derlemede okur).
5. **Settings → Deployment Protection:** önizlemeler için "Vercel Authentication" açık kalsın (varsayılan).

### 2.7 İlk giriş ve son adımlar
1. `https://<proje-adı>.vercel.app` → Admin ile giriş → ilk girişte şifre değiştirilir.
2. **Render'dan `Seed__AdminPassword`'ü silin** (Environment → sil → Save). Hesap zaten var; değişkenin durmasına gerek yok.
3. Brevo'ya Render'ın çıkış IP'lerini ekleyin (§2.4 madde 5).
4. Duman testini yapın (§3).

## 3. Canlı duman testi (kurulumdan ve her büyük değişiklikten sonra)

| # | Kontrol | Beklenen |
|---|---|---|
| 1 | Ana sayfa açılır, `curl -I https://<proje>.vercel.app/giris` | `200`; `Content-Security-Policy`, `X-Frame-Options: DENY`, `Strict-Transport-Security` başlıkları var |
| 2 | `https://<servis>.onrender.com/api/v1/faculties` (Vercel'siz) | `403 proxy.direct_access_denied` |
| 3 | Aynı istek Vercel üzerinden: `https://<proje>.vercel.app/api/v1/faculties` | `200` |
| 4 | Her demo rolüyle giriş (yetkili, danışman1, ogrenci1) | Menüler role göre; danışman yalnızca kendi öğrencilerini görür |
| 5 | Yeni öğrenci kaydı (gerçek bir e-posta adresiyle) | Doğrulama e-postası gelir (spam klasörüne de bakın), bağlantı açılır |
| 6 | Admin → Loglar | Giriş olaylarında **kullanıcının gerçek IP'si** görünür (Vercel'in IP'si değil) |
| 7 | Sayfayı yenile (F5) | Oturum devam eder (refresh cookie aynı adresten çalışıyor) |
| 8 | 30 dk işlem yapma | Uyarı + otomatik çıkış |

Hafif ZAP taraması (yalnızca temel/pasif tarama; canlıda saldırı denemesi ve yük testi yapılmaz):
```bash
docker run --rm -t ghcr.io/zaproxy/zaproxy:2.17.0 zap-baseline.py -t https://<proje>.vercel.app
```

## 4. İşletme

### 4.1 Ücretsiz plan sınırları

| Servis | Sınır | Aşılırsa |
|---|---|---|
| Render | 750 saat/ay (tek servis için yeterli), 512 MB; **15 dk istek gelmezse uyur**, ilk istek ~1 dk sürer | Servis ay sonuna kadar durur |
| Neon | 100 CU-saat/ay, 0,5 GB; **5 dk sorgu yoksa uyur** | Veritabanı ay sonuna kadar durur |
| Vercel Hobby | Ticari olmayan kullanım; aylık istek/işlem kotaları | Proje durur |
| Brevo | Günde 300 e-posta | E-postalar outbox'ta bekler, ertesi gün gider |
| GitHub Actions | Gizli repo: ayda 2000 dk | CI durur, PR birleştirilemez |

- Render uyanıkken arka plan işleri (e-posta kuyruğu, aktarım, temizlik) veritabanını birkaç saniyede bir sorgular; Neon da uyanık kalır.
  Render uyuyunca ikisi de uyur. 100 CU-saat ≈ en küçük boyutta günde ~13 saat uyanıklık: normal demo kullanımı için yeterli.
- **"Siteyi uyanık tut" (uptime/ping) servisleri kullanmayın.** Render hiç uyumazsa Neon da uyumaz ve aylık süre ~3 haftada biter.
- İlk açılış yavaşsa (Render uyanıyor) Vercel 120 sn'ye kadar bekler; nadiren ilk istek hata verirse sayfayı yenilemek yeterlidir.
- Her ay başında Neon (Usage) ve Render (Billing → Free usage) panellerine bir göz atın.

### 4.2 Yeni sürüm yayınlama ve geri alma
- Akış değişmez: branch → PR → CI yeşil → main'e birleştir. Vercel main'i otomatik yayınlar; Render, main'deki kontroller yeşil olunca yayınlar.
- Migration'lar API açılırken otomatik uygulanır (yalnızca eklenir, eskiler değişmez).
- **Geri alma:** Vercel → Deployments → önceki sürüm → "Instant Rollback". Render → Events → önceki deploy → "Rollback".
  Migration içeren bir sürüm geri alınırsa veritabanı şeması yeni kalır; geri almadan önce o sürümde migration olup olmadığına bakın.

### 4.3 Yedekleme ve geri yükleme
**Haftalık yedek** (Docker Desktop açıkken, proje klasöründe):
```powershell
powershell -ExecutionPolicy Bypass -File scripts\neon-yedek.ps1
```
Neon bağlantı adresi sorulur (Neon → Connect, `postgresql://...`; ekrana yazılmaz). Yedek `Belgeler\ogrenci-danisman-yedekler` klasörüne
`neon-YYYY-AA-GG-SSDD.dump` adıyla iner. Yedekler kişisel veri içerir: repoya koymayın, paylaşmayın. TC ve notlar yedekte de şifrelidir.

**Geri yükleme** (önce boş bir veritabanına deneyin, ör. Neon'da yeni bir branch):
```powershell
docker run --rm -it -v "$HOME\Documents\ogrenci-danisman-yedekler:/yedek" postgres:17-alpine `
  pg_restore --no-owner --no-privileges --dbname "postgresql://...hedef..." /yedek/neon-YYYY-AA-GG-SSDD.dump
```
Geri yüklenen veritabanının okunabilmesi için Render'daki `Encryption__Key` yedeği alındığı zamandaki anahtar olmalıdır.

### 4.4 Loglar ve sorun takibi
- **Render → Logs:** API logları (JSON). Her hata yanıtındaki `traceId` loglarda aranabilir. Kişisel veri ve sorgu metni loglanmaz.
- **Vercel → Logs:** ara kod ve sayfa istekleri. Hobby planda loglar kısa süre (yaklaşık 1 saat) tutulur.
- **Admin paneli → Loglar:** değişiklik, giriş ve kişisel veri erişim kayıtları (silinemez).

### 4.5 Anahtar değiştirme
| Anahtar | Değişince ne olur | Nasıl |
|---|---|---|
| `Jwt__SigningKey` | Herkesin oturumu kapanır, yeniden giriş yapılır | Render'da değiştir |
| `ReverseProxy__SharedSecret` | Değişiklik iki yerde birden yapılmazsa API istekleri 403 alır | Render ve Vercel'de **aynı anda** değiştir, Vercel'de Redeploy |
| `Email__Brevo__ApiKey` | Yeni anahtar gelene kadar e-postalar kuyrukta bekler | Brevo'da yeni anahtar → Render'da değiştir → eskisini Brevo'da sil |
| `Encryption__Key` | **Değiştirilemez:** şifreli veriler eski anahtarla okunur, yeniden şifreleme aracı yoktur | — |

Bir anahtarın sızdığından şüphelenilirse hemen değiştirin. Brevo anahtarında ayrıca Brevo'daki gönderim loglarına bakın.

## 5. Sorun giderme

| Belirti | Olası neden | Çözüm |
|---|---|---|
| `/api` istekleri `503 proxy.not_configured` | Vercel'de `API_ORIGIN` / `API_PROXY_SECRET` yok, Production'a eklenmemiş, https değil veya ekledikten sonra Redeploy yapılmamış | §2.6 madde 3-4 |
| Vercel üzerinden `403 proxy.direct_access_denied` | İki taraftaki gizli anahtar farklı | Vercel ve Render'daki değerleri karşılaştırın, Vercel'de Redeploy |
| İlk istek çok uzun sürüyor / 504 | Render uyanıyor (~1 dk) | Birkaç saniye sonra yenileyin |
| Render deploy'u "Failed", log `OptionsValidationException` | Eksik/hatalı ortam değişkeni | Logdaki ayar adını düzeltin |
| Log: `could not connect` / sertifika hatası | Neon adresi yanlış, havuzlu adres kullanılmış veya `SSL Mode` hatalı | §2.3 madde 4-5 |
| E-posta gelmiyor | Spam klasörü; Brevo gönderen doğrulanmamış; Render IP'si Brevo'da yetkili değil; günlük 300 sınırı | Render logunda `E-posta ... gönderilemedi` satırındaki Brevo mesajına bakın (§2.4) |
| E-postadaki bağlantı yanlış adrese gidiyor | `App__PublicBaseUrl` hatalı | Render'da düzeltin (https, sonunda `/` yok) |
| Herkes aynı anda "çok fazla istek" (429) alıyor | Kullanıcı IP'si iletilmiyor (ara kod çalışmıyor) | Vercel → Logs'ta ara kod hatası; Admin loglarında IP'ler aynı mı? |
| Neon "compute time quota exceeded" | Aylık CU-saat bitti | Ay başını bekleyin; uptime servisi kullanılıyorsa kapatın (§4.1) |

## 6. Gerçek kullanıma geçmeden önce (okul kararı gerektirir)
- Barındırma ve KVKK: sunucular yurt dışında, Vercel Hobby ticari olmayan kullanım içindir. Okulun sunucusu veya yurt içi bir sağlayıcı değerlendirilmeli.
- Okulun kendi alan adı ve e-posta sunucusu (SMTP): `Email__Provider=Smtp` ile kod değişmeden kullanılabilir (Render ücretli planda SMTP açıktır).
- Demo verisi kapatılır (`Seed__DemoData=false`) ve veritabanı temiz kurulur; KVKK aydınlatma metni hukuk biriminden onaylı olmalı.
- Okulun öğrenci bilgi sistemi API'si bağlanır (`SchoolRegistry__*`).
