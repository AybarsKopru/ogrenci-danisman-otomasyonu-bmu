# Güvenlik Testleri, Taramalar ve Yük Testi

Bu belge sistemin güvenliğinin ve dayanıklılığının **nasıl denendiğini**, son sonuçları ve bilinçli olarak kabul edilen
riskleri anlatır. Tüm denemeler ayrı bir **test sisteminde** yapılır (`e2e/e2e.env`, port 8180): yalnızca demo/test verisi
ve yalnızca bu sisteme ait anahtarlar kullanılır. Canlı sisteme saldırı taraması veya yük testi yapılmaz.

## 1. Özet (son çalıştırma: 2026-10-10)

| Deneme | Araç | Ne zaman çalışır | Sonuç |
|---|---|---|---|
| Uçtan uca testler | Playwright 1.63 | Her PR ve main (CI `docker` işi) | 38/38 geçti |
| Erişilebilirlik | axe-core (WCAG 2.1 A/AA) | Uçtan uca testlerle | 18 sayfa/pencere, ihlal yok |
| Gizli bilgi taraması | gitleaks 8.28 | Her PR, main, haftalık | Tüm git geçmişi temiz |
| İmaj açıkları | Trivy 0.65 | Her PR, main, haftalık | API ve web imajında düzeltmesi olan yüksek/kritik açık yok |
| Dockerfile yapılandırması | Trivy | Her PR, main, haftalık | Bulgu yok |
| Web taraması (pasif) | OWASP ZAP 2.17 baseline | Her PR, main, haftalık | 62 kural geçti, 0 uyarı |
| API taraması (aktif saldırı) | OWASP ZAP 2.17 API scan | Haftalık ve elle | 119 kural geçti; SQL/komut enjeksiyonu, XSS, yol aşımı vb. bulgu yok; ~20.000 saldırı isteğinde hiç 500 hatası yok |
| Yük testi | k6 2.3 | Elle | 60 ve 300 eşzamanlı kullanıcıda hata %0 |

## 2. Uçtan uca testler (`e2e/`)
Gerçek tarayıcı (Chromium) gerçek sisteme bağlanır; backend taklit edilmez.

| Dosya | Neyi korur |
|---|---|
| `setup.spec.ts` | İlk Admin hesabı ilk girişte şifresini değiştirmeden hiçbir sayfaya geçemez; eski şifre geçersiz olur |
| `auth.spec.ts` | Her rol kendi ana sayfasını/menüsünü görür; yanlış şifre; girişten sonra kaldığı sayfaya dönme; **açık yönlendirme yok** (`?devam=//kotu-site`); sayfa yenilenince oturumun sürmesi; bir sekmede çıkışın diğer sekmeyi de kapatması |
| `registration.spec.ts` | Öğrenci kaydı → KVKK onayı zorunlu → doğrulanmadan giriş yok → Mailpit'teki bağlantıyla doğrulama → Öğrenci İşleri onayı ve danışman ataması → danışman TC'yi maskeli görür → onaydan sonra öğrenci TC değiştiremez (403 `student.registration_locked`) |
| `authorization.spec.ts` | Rol politikaları (401/403 tablosu); danışman başka danışmanın öğrencisini/notlarını göremez, listede de görmez, öğrenci aktaramaz; Admin ve Öğrenci İşleri not içeriğini okuyamaz; **aktarmadan sonra eski danışman 403 alır, notlar yeni danışmana salt okunur geçer**; rolü olmayan sayfada "yetkiniz yok" |
| `security.spec.ts` | Sayfa ve API güvenlik başlıkları; hata yanıtında iç ayrıntı yok; refresh token cookie'si `HttpOnly + Secure + SameSite=Strict + Path=/api/v1/auth`; access token tarayıcı depolamasında yok; arama metni adres çubuğunda yok; not içeriğindeki HTML/script çalışmaz (XSS); robots.txt |
| `accessibility.spec.ts` | Herkese açık sayfalar, dört rolün tüm ana sayfaları, öğrenci detayı, notlar ve not penceresi için axe taraması |
| `mobile.spec.ts` | Telefon ekranında (Pixel 7) sayfaların yatay taşmaması, menünün açılıp kapanması |

Testler her çalıştırmada kendi verisini (yeni öğrenci, atama, not) API ile oluşturur; birbirine ve sıralamaya bağlı değildir.
Çalıştırma: README "Uçtan uca testler".

## 3. Taramalar (`.github/workflows/security.yml`)

### gitleaks — repoda şifre/anahtar var mı?
Tüm git geçmişi taranır. Bilinçli olarak commit'lenen test değerleri (`backend/tests/`, `e2e/`) `.gitleaks.toml`'da gerekçesiyle
hariç tutulur. Gerçek anahtarlar yalnızca `.env`'de durur (commit'lenmez).
Yerelde: `docker run --rm -v "$PWD:/repo" ghcr.io/gitleaks/gitleaks:v8.28.0 git /repo --config /repo/.gitleaks.toml --redact`

### Trivy — imajlarda bilinen açık var mı?
API ve web imajları derlenip **düzeltmesi yayımlanmış** yüksek/kritik açıklar aranır (düzeltmesi olmayan açık için yapılabilecek
bir şey olmadığından CI'yı durdurmaz; Dependabot taban imaj güncellemelerini haftalık önerir). Dockerfile'lar da yapılandırma
hatalarına karşı taranır.

### OWASP ZAP — çalışan sisteme dışarıdan bakış
- **Temel (pasif) tarama** her PR'da: sayfalar gezilir, yanıtlar güvenlik açısından incelenir. `security/zap-kurallar.tsv`'de
  olmayan her yeni uyarı CI'yı kırmızı yapar: bulgu ya düzeltilir ya da gerekçesiyle o dosyaya eklenir.
- **API (aktif) taraması** haftalık ve elle (Actions → Güvenlik taraması → Run workflow): OpenAPI sözleşmesindeki her uç noktaya
  Öğrenci İşleri yetkisiyle saldırı girdileri (SQL/komut/şablon enjeksiyonu, XSS, yol aşımı, XXE, Log4Shell...) gönderilir.
- Raporlar (HTML) iş akışının "Artifacts" bölümünde 14 gün saklanır.

## 4. Bu aşamada bulunan ve düzeltilen sorunlar
| Bulgu | Kaynak | Düzeltme |
|---|---|---|
| Web imajında (nginx 1.29 / Alpine 3.23) 43 yüksek seviyeli açık (curl, OpenSSL, expat, pcre2...) | Trivy | nginx'in güncellenen kararlı hattına (1.30, Alpine 3.24) geçildi; derlemede işletim sistemi yamaları uygulanıyor; kullanılmayan curl kaldırıldı |
| `Cross-Origin-Embedder-Policy` / `Cross-Origin-Resource-Policy` başlıkları yok | ZAP | nginx'e eklendi (`require-corp`, `same-origin`) |
| Arama motorlarına "dizine ekleme" denmiyor | ZAP | `robots.txt` ve `X-Robots-Tag: noindex, nofollow` |
| Başarısız oturum yenilemede yanıt gövdesi okunmuyor, tarayıcı isteği açık tutuyordu | Uçtan uca testler | Gövde okunup bırakılıyor (birim testiyle korunuyor) |
| Kapalı form alanının açıklama metni (ör. "Önce fakülte seçin.") düşük kontrastlı | axe | Tema: kapalı alan açıklaması da WCAG AA kontrastında |
| E-posta bağlantılarını imzalayan Data Protection anahtarları veritabanında şifresiz ("unencrypted form"): veritabanı kopyasıyla Admin dahil her hesap için sahte şifre sıfırlama bağlantısı üretilebilirdi | Canlı öncesi inceleme (2026-10-10) | Anahtarlar `ENCRYPTION_KEY`'den HKDF ile türetilen anahtarla AES-256-GCM şifreli yazılıyor (`DataProtectionKeyEncryption`); test: `DataProtectionKeyTests` |
| Başkasının TC'si / öğrenci numarasıyla açılıp e-postası hiç doğrulanmayan kayıt, gerçek öğrencinin kaydını süresiz engelliyordu | Canlı öncesi inceleme | E-postası 7 gün içinde doğrulanmayan, onaylanmamış öz kayıtlar saatlik arka plan işiyle silinir (log'a düşer); test: `UnconfirmedRegistrationCleanupTests` |
| `App:PublicBaseUrl` canlıda `http://` kabul ediyordu (token'lı bağlantılar şifresiz gidebilirdi) | Canlı öncesi inceleme | Yalnızca `https`; `http` sadece `localhost`/`127.0.0.1` için |
| API 30 MB'a kadar istek gövdesi kabul ediyordu (dosya yükleme yokken) | Canlı öncesi inceleme | Kestrel ve nginx'te 1 MB sınırı (aşılınca `413`) |
| Canlıda Render adresi (`*.onrender.com`) internete açık: Vercel atlanarak sahte IP başlığıyla hız sınırı ve loglar aldatılabilirdi; Vercel arkasında da tüm kullanıcılar tek IP (Vercel) görünürdü | Aşama 7 hazırlığı (2026-10-11) | Vercel ara kodu gizli anahtar + doğrulanmış kullanıcı IP'si ekler; API anahtarsız isteği `403` ile reddeder (`EdgeProxyMiddleware`); test: `EdgeProxyTests`, `middleware.test.ts` |
| IPv6'da bir bağlantının elindeki /64 bloğuyla (milyarlarca adres) giriş hız sınırı atlatılabilirdi | Aşama 7 hazırlığı | Hız sınırı IPv6 adreslerini /64 bloğuyla sayar; test: `EdgeProxyTests` |
| E-posta sağlayıcısının zaman aşımı (`TaskCanceledException`) arka plan işinde "kapanma" sanılıp yakalanmıyor, .NET bütün API'yi durdurabiliyordu | Aşama 7 hazırlığı | Arka plan işleri yalnızca uygulama kapanırken iptal kabul eder; test: `EmailOutboxTests`, `BrevoEmailSenderTests` |
| Demo hesaplarının var olmayan adreslerine (`*@demo.local`) giden e-postalar geri dönüp e-posta sağlayıcısı hesabını askıya aldırabilirdi | Aşama 7 hazırlığı | Brevo ile ayrılmış alan adlarına gönderim yapılmaz; test: `BrevoEmailSenderTests` |

## 5. Bilinçli olarak kabul edilen riskler
| Konu | Neden kabul edildi | Önlem |
|---|---|---|
| CSP `style-src 'unsafe-inline'` | MUI (Emotion) stilleri çalışma anında `<style>` olarak ekler | `script-src 'self'`: dışarıdan veya satır içi script çalışamaz; stil enjeksiyonunun etkisi sınırlı |
| ZAP yanlış alarmları (kütüphane kodundaki sayı/sözcükler, rastgele iz numarasının "kredi kartı" sanılması) | Gerçek bir sorun değil | Gerekçeleri `security/zap-kurallar.tsv`'de |
| Hesap kilitleme saldırgan tarafından tetiklenebilir (bir hesaba 5 yanlış şifre → 15 dk kilit) | Kaba kuvvet saldırısına karşı bilinçli tercih; ZAP taraması sırasında Öğrenci İşleri demo hesabı bu yüzden kilitlendi | Kilit 15 dk sonra kendiliğinden açılır; IP başına giriş hız sınırı; kilitlenmeler log'a ve panele düşer |

## 6. Yük testi (`load/yuk-testi.js`)
Dönem başı yoğunluğunu taklit eder: danışmanlar (%60) öğrenci listesi → detay → notlar, Öğrenci İşleri (%20) filtreli liste ve
danışman listesi, öğrenciler (%20) kendi bilgileri ve danışmanı; kullanıcılar her adım arasında 1-7 sn düşünür. Ayrıca saniyede
2 giriş yapılır. Eşikler: hata oranı < %1, okuma isteklerinin %95'i < 500 ms, girişlerin %95'i < 1,5 sn.

**Çalıştırma** (yalnızca test sistemine; hız sınırı yükseltilir, aksi halde kullanıcı başına 300 istek/dk sınırı 429 döndürür):
```bash
RATE_LIMIT_GLOBAL_PER_MINUTE=1000000 docker compose -p ogrenci-e2e --env-file e2e/e2e.env up -d
k6 run load/yuk-testi.js                       # 60 eşzamanlı kullanıcı (varsayılan)
k6 run -e PEAK_USERS=300 load/yuk-testi.js     # zorlama
```
k6 kurulu değilse: `docker run --rm -i --network ogrenci-e2e_default -e BASE_URL=http://web:8080 grafana/k6 run - < load/yuk-testi.js`

**Sonuçlar** (2026-10-10, geliştirici bilgisayarı, Docker Desktop; 3 dk 20 sn):

| Eşzamanlı kullanıcı | İstek | Hata | Okuma p95 | Okuma en yavaş | Giriş p95 | API işlemci | API bellek |
|---|---|---|---|---|---|---|---|
| 60 | 3.556 (20/sn) | %0 | 7 ms | 22 ms | 60 ms | ~%1 | 158 MB |
| 300 | 16.748 (94/sn) | %0 | 6 ms | 22 ms | 57 ms | ~%42 | 164 MB |

**Sınırlamalar:** Test sisteminde az sayıda demo öğrenci var; gerçek veri (binlerce öğrenci) ile liste sorguları daha pahalı olur
(arama trigram indeksiyle, sayfalama sunucuda yapıldığı için büyük artış beklenmez). Canlı ortamın (Render ücretsiz plan: 0,1 işlemci,
512 MB bellek; uykudan uyanma gecikmesi) bu bilgisayardan çok daha zayıf olduğu unutulmamalı. Canlıda yük testi yapılmaz; gerekirse
Aşama 7'de birkaç kullanıcılık hafif bir ölçüm (ör. `PEAK_USERS=5`) kullanıcı onayıyla yapılabilir.
