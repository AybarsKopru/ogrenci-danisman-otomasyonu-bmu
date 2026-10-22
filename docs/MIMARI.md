# Mimari ve Güvenlik Kararları

Bu belge sistemin nasıl kurulduğunu ve **neden** böyle kurulduğunu özetler. Yeni bir özellik eklerken
buradaki kurallara uyulması beklenir.

## 1. Katmanlar (Clean Architecture)

```
Api  ──►  Application  ──►  Domain
 │             ▲
 └──► Infrastructure ──┘
```

| Katman | Sorumluluk | Örnek |
|---|---|---|
| **Domain** | İş varlıkları ve değişmez kurallar. Hiçbir pakete bağımlı değildir | `Student.Approve()` yalnızca onay bekleyen kaydı onaylar; TC kontrol hanesi doğrulanır |
| **Application** | İş akışları (use case), istek/yanıt modelleri, doğrulama kuralları, kayıt bazlı yetki kontrolü | `StudentService.GetAsync`: danışman yalnızca kendi öğrencisini görür |
| **Infrastructure** | Veritabanı, Identity, JWT, şifreleme, e-posta | `AppDbContext`, `AuthService`, `AccountNotifier` |
| **Api** | HTTP: uç noktalar, rol politikaları, hata biçimi, güvenlik başlıkları, hız sınırı | `StudentsController` |

Beklenen hatalar istisna fırlatılmadan `Result` / `Error` ile döner (`student.not_found` gibi bir kod + Türkçe mesaj);
Api katmanı bunları HTTP yanıtına çevirir.

## 2. API sözleşmesi
- Tüm uç noktalar `/api/v1` altında. Kırıcı bir değişiklik gerekirse `/api/v2` açılır, eski sürüm bir süre korunur
- JSON alan adları camelCase, enum'lar metin (`"PendingApproval"`), tarihler ISO 8601
- **Hata biçimi** (RFC 9457 Problem Details): `{ type, title, status, detail, code, traceId, errors? }`
  - `code`: frontend'in hatayı tanıması için sabit kod (ör. `student.registration_locked`)
  - `errors`: alan bazlı doğrulama hataları (`{"personal.nationalId": ["..."]}`); form alanlarının yanında gösterilir
  - `traceId`: aynı değer `X-Request-Id` başlığında ve sunucu loglarında bulunur; destek talebinde kullanılır
- Listeler sayfalıdır: `?page=1&pageSize=20` (en fazla 100), yanıt `{ items, page, pageSize, totalCount, totalPages }`
- **Eşzamanlı düzenleme koruması:** Güncellenebilen kayıtlar `version` alanı döner; güncelleme isteğinde son okunan `version`
  gönderilir. Bu arada başkası kaydı değiştirdiyse `409 concurrency.conflict` döner (sessizce üzerine yazılmaz)
- JSON'da sayılar yalnızca sayı olarak kabul edilir (`"3"` değil `3`); sözleşmede tipler kesindir
- OpenAPI sözleşmesi `/api/openapi/v1.json` adresinde. Kopyası `frontend/src/api/openapi.json`'da durur ve frontend tipleri
  buradan üretilir. Backend testi (`ApiContractTests`) kopyanın güncel olduğunu, CI da üretilen tiplerin kopyayla aynı olduğunu
  kontrol eder: bir istek/yanıt modeli değişip frontend güncellenmezse CI kırmızı olur

## 3. Kimlik doğrulama ve oturum
- **Access token (JWT, 15 dk)** gövdede döner, frontend bellekte tutar. **Refresh token (7 gün)** `HttpOnly + Secure +
  SameSite=Strict` cookie'de, yalnızca `/api/v1/auth` yoluna gönderilir. JavaScript refresh token'ı okuyamaz (XSS'e karşı)
- Refresh token **tek kullanımlıktır**; kullanılmış bir token 30 sn'den sonra tekrar gelirse çalınmış sayılır ve kullanıcının tüm oturumları kapatılır
- Veritabanında refresh token'ın kendisi değil SHA-256 özeti tutulur
- **Her istekte oturum kontrolü:** Token'daki oturum damgası, kullanıcının güncel güvenlik damgasıyla karşılaştırılır.
  Hesap pasifleşince veya şifre değişince açık oturumlar token süresini beklemeden kapanır (sonuç 60 sn önbelleklenir)
- 5 hatalı şifrede hesap 15 dk kilitlenir; kayıtlı olmayan e-postalarda da aynı süre harcanır (e-posta tahmini zorlaşır)
- Şifre: en az 10 karakter, büyük/küçük harf ve rakam. Admin hiçbir zaman kullanıcı şifresi görmez/belirlemez:
  personel hesapları **davet bağlantısıyla** açılır, unutulan şifre **sıfırlama bağlantısıyla** yenilenir
- E-posta bağlantılarındaki token'lar türüne göre ayrıdır ve süreleri farklıdır: şifre sıfırlama 2 saat (tek kullanımlık),
  e-posta doğrulama 3 gün, davet 7 gün. Bir türün token'ı diğerinde kullanılamaz
- Bu bağlantıları imzalayan Data Protection anahtarları veritabanında **şifreli** saklanır (`ENCRYPTION_KEY`'den türetilen anahtarla
  AES-256-GCM): veritabanının bir kopyasını ele geçiren biri sahte şifre sıfırlama bağlantısı üretemez. Bağlantı adresi
  (`App:PublicBaseUrl`) `https` olmalıdır; `http` yalnızca `localhost` deneme sistemlerinde kabul edilir

## 4. Yetkilendirme
1. **Rol politikası** (Api): uç noktaya hangi rollerin girebileceği. `[Authorize]` konulmayan uç nokta varsayılan olarak kapalıdır
2. **Kayıt bazlı kontrol** (Application): "bu danışman bu öğrencinin **şu anki** danışmanı mı?" her istekte veritabanından sorulur.
   Atanmamış öğrenciye erişim `403 student.access_denied` döner (öğrencinin var olup olmadığı da söylenmez)
3. Öğrenci işlemlerinde kullanıcı kimliği her zaman token'dan alınır (`/me/...`); URL'de başkasının kimliğini yazmak mümkün değildir

| İşlem | Admin | Okul Yetkilisi | Danışman | Öğrenci |
|---|:-:|:-:|:-:|:-:|
| Öğrenci listesi / detayı | ✔ | ✔ | Yalnızca kendi öğrencileri, TC maskeli | Yalnızca kendisi |
| Öğrenci ekleme, düzeltme, onay/ret, akademik durum | ✔ | ✔ | ✘ | ✘ |
| Danışman atama / aktarma | ✔ | ✔ | ✘ | ✘ |
| İletişim/adres/veli bilgisi güncelleme | ✔ | ✔ | ✘ | Kendisi, her zaman |
| Kimlik/okul bilgisi güncelleme | ✔ | ✔ | ✘ | Kendisi, yalnızca onaydan önce |
| Danışman hesabı açma / düzenleme | ✔ | ✘ | Kendi ofis ve görüşme bilgileri | ✘ |
| Kullanıcı yönetimi, fakülte/bölüm | ✔ | ✘ | ✘ | ✘ |
| Öğrenci / danışman silme (çöp kutusu) ve geri alma | ✔ | ✘ | ✘ | ✘ |

## 5. Kişisel verilerin korunması (KVKK)
- **Şifreli alanlar** (AES-256-GCM): TC kimlik no, danışman notları, kuyruktaki e-posta içerikleri
- **TC arama özeti** (HMAC-SHA256, anahtarlı): şifreli TC'yi çözmeden tekrar kaydı engeller ve TC ile arama yapılabilir
- Danışmana TC maskeli gösterilir (`12*******34`); danışmanlık için gerekmez
- Kayıtta KVKK aydınlatma metni onaylanır; onaylanan **metin sürümü ve zamanı** saklanır. Metin değişince sürüm artırılır
- Bilinçli olarak tutulmayan veriler: sağlık, kan grubu, engel durumu, din, anne/baba adı
- Kayıt formunda bir çakışma olduğunda (aynı TC / e-posta) **hangi alanın** çakıştığı söylenmez: başkasının kayıtlı olup olmadığı öğrenilemez
- E-postası **7 gün** içinde doğrulanmayan ve onaylanmamış öz kayıtlar (öğrenci, veliler, hesap) saatlik arka plan işiyle silinir
  (`Registration:UnconfirmedRetentionDays`). Böylece başkasının TC'siyle açılıp hiç doğrulanmayan bir kayıt gerçek öğrencinin kaydını
  süresiz engelleyemez. Yalnızca şifresi olan öz kayıtlar silinir; personel davetleri ve Öğrenci İşleri / okul aktarımının açtığı hesaplar,
  onaylanmış veya danışman atanmış kayıtlar hiç silinmez. Silme otomatik değişiklik loguna ve `UnconfirmedRegistrationDeleted` olayına düşer
- API yanıtları `Cache-Control: no-store` ile döner (tarayıcı/proxy önbelleğinde kişisel veri kalmaz)
- Loglarda kişisel veri yok: istek logları sorgu metnini (`?search=...`) içermez; nginx de sorgu metnini loglamaz

## 6. Veritabanı
- PostgreSQL 17; şema EF Core migration'larıyla yönetilir, uygulama açılışında otomatik uygulanır. Migration'lar **yalnızca eklenir**
- Veritabanı seviyesinde garanti edilen kurallar: öğrenci başına tek aktif danışman (kısmi benzersiz indeks), benzersiz
  TC/öğrenci no/e-posta, sınıf 0-7, reddedilen kayıtta gerekçe zorunlu
- Eşzamanlılık: PostgreSQL `xmin` sistem sütunu sürüm olarak kullanılır
- Türkçe: isim sütunları Türkçe sıralama kuralıyla (ICU `tr-TR`) sıralanır; arama Türkçe karakterden bağımsızdır
  ("celik" → "Çelik") ve trigram indeksiyle hızlıdır
- Kalıcı silme yok (tek istisna: süresi dolan doğrulanmamış öz kayıtlar, bkz. §5): hesaplar pasifleştirilir, öğrenciler akademik durumla (mezun/ayrıldı) kapatılır, atamalar bitiş tarihiyle kapanır
- **Çöp kutusu** (2026-10-22): Admin öğrenci ve danışmanı gerekçesiyle "siler"; kayıt `DeletedAt`/`DeletedByUserId`/`DeletionReason` ile işaretlenir
  (veritabanı kısıtı: silinmiş kayıtta gerekçe zorunlu), giriş hesabı kapanır ve oturumları anında düşer, Admin geri alabilir
  - Öğrencide **genel sorgu filtresi** var (`HasQueryFilter`): silinen öğrenci hiçbir listede, detayda, dışa aktarmada, istatistikte görünmez.
    Yalnızca çöp kutusu, log ekranı ve **tekrar kayıt kontrolleri** (`IgnoreQueryFilters`) görür: silinmiş öğrencinin TC/numarasıyla yeni kayıt
    açılamaz, okul aktarımı bu satırı çakışma sayar. Silmede aktif danışman ataması kapanır; geri alınan öğrenciye danışman elle yeniden atanır
  - Danışmanda genel filtre **yok** (atama geçmişi ve notlar silinmiş danışmana bağlı kalmalı; filtre bu satırları sessizce gizlerdi).
    Danışman listeleri, atama ve istatistik sorguları `DeletedAt == null` koşulunu açıkça yazar. Aktif öğrencisi olan danışman silinemez;
    yazdığı notlar öğrencide kalır ve yazan "Silinmiş danışman" görünür
  - Hesap silinmeden önce pasifse geri alınınca da pasif kalır; çöp kutusundaki bir kaydın hesabı Kullanıcılar ekranından açılamaz

## 7. Danışman notları
- Erişim: yalnızca öğrencinin **şu anki** danışmanı (her istekte veritabanından kontrol). Admin, Okul Yetkilisi ve öğrenci not içeriğini göremez
- Öğrenci aktarılınca notlar öğrenciyle birlikte yeni danışmana geçer; eski danışman artık hiçbirini göremez
- Notu yalnızca **yazan** danışman (o öğrencinin danışmanıyken) düzenler/siler; yeni danışman eski notları yalnızca okur
- Konu ve içerik şifreli; silme "silindi" işaretiyle yapılır (iz kalır)

## 8. Okul öğrenci bilgi sistemi entegrasyonu
- Tek arayüz: `ISchoolRegistryClient`. Şu an `MockSchoolRegistryClient` (deneme verisi); okulun API'si gelince HTTP uygulaması yazılır
  ve `SchoolRegistry:Provider` ayarıyla seçilir. API anahtarı yalnızca `.env`'de (`SCHOOL_REGISTRY_API_KEY`)
- Aktarım **önizle → onayla** akışıyla çalışır; uzun işler arka plan işleyicisinde yapılır, API hemen döner (202)
- Her kayıt formlarla aynı kurallarla doğrulanır ve sınıflandırılır: yeni / güncelle / aynı / onay bekleyen kendi kaydı / çakışma / hatalı / yoksayılan
- Okul sistemi kimlik ve okul bilgileri için **asıl kaynaktır**; iletişim ve veli bilgileri öğrencinindir, aktarımda üzerine yazılmaz.
  Okuldan telefon/veli gelmezse kayıt yine açılır ve "iletişim bilgisi eksik" işaretlenir; öğrenci ilk girişte tamamlar
- Onay anında her satır **yeniden kontrol edilir** (önizlemeden sonra veri değişmiş olabilir); her satır ayrı veritabanı işleminde uygulanır,
  biri hata verirse diğerleri etkilenmez; işleyici yeniden başlarsa kaldığı yerden devam eder. Aynı aktarım tekrar çalıştırılabilir (zararsız)
- Önizleme 60 dk içinde onaylanmazsa geçersiz olur. Aynı anda tek aktarım çalışır
- KVKK: okuldan gelen ham veri (TC içerir) şifreli saklanır ve aktarım bitince/iptal edilince silinir

## 9. Dışa aktarma (Excel / PDF)
- Liste ile aynı görünürlük ve filtre kuralları (`StudentQueries`); danışman yalnızca kendi öğrencilerini indirir
- Dosyaya TC ve veli bilgisi yazılmaz; arama terimi (TC olabilir) dosyadaki filtre açıklamasına yazılmaz
- Her dosyada oluşturan kişi, tarih (Türkiye saati) ve KVKK uyarısı; Excel hücreleri metin olarak yazılır (formül enjeksiyonuna karşı)
- Tek seferde en fazla 5000 satır (`Export:MaxRows`); fazlası için filtre istenir
- QuestPDF Topluluk lisansı kullanılır (kâr amacı gütmeyen / yıllık geliri 1 milyon USD altı kurumlar için ücretsiz)

## 10. Log kaydı (audit log)
- **Otomatik:** Her `SaveChanges`'ta değişen kayıtlar (öğrenci, veli, danışman, atama, not, fakülte/bölüm, aktarım, kullanıcı, rol)
  `AuditInterceptor` tarafından aynı veritabanı işleminde loglanır: kim, ne zaman, hangi kayıt, yalnızca değişen alanların eski/yeni
  değeri, IP, traceId. Kodun hiçbir yerinde log yazmayı unutmak mümkün değildir
- **Olay kayıtları:** Güvenlik (giriş, başarısız giriş ve nedeni, kilitlenme, çıkış, şifre işlemleri, oturum çalınma şüphesi) ve
  kişisel veri erişimi (öğrenci detayı görüntüleme ve TC'nin tam gösterilip gösterilmediği, not okuma, dışa aktarma, okul kaydı sorgusu)
- **Gizlilik:** TC maskeli; not konusu/içeriği `[gizli]`, şifre özeti `[ayarlandı]` olarak yazılır. Admin de bu verileri loglardan göremez.
  Hangi alanın nasıl yazılacağı tek yerde: `AuditPolicy`
- **Gösterim:** İşlem, tablo, alan adları ve değerler Türkçe gösterilir (`AuditLabels`: "AcademicStatus: Active" → "Akademik durum: Aktif");
  kimlik alanlarında kimlik yerine kaydın adı (bölüm, danışman, kullanıcı), listede kaydın adı ("Ayşe Yılmaz (233301006)") ve neyin değiştiği görünür.
  Log ekranı ve Excel aynı metni kullanır. Yeni bir alan veya olay ayrıntısı loglanmaya başlarsa `AuditLabels`'a da eklenir
  (`EveryAuditAction_HasATurkishLabel` testi işlem adlarını korur). Çöpe taşıma/geri alma ayrı işlem adıyla (`MovedToTrash`, `RestoredFromTrash`) yazılır
- **Excel'e aktarma:** `GET admin/audit-logs/export` listeyle aynı filtrelerle, en fazla 20.000 kayıt (`Export:MaxAuditLogRows`); dosyada KVKK uyarısı,
  hücreler metin; dışa aktarmanın kendisi `AuditLogsExported` olayı olarak loglanır
- **Kişi:** HTTP isteğinde token'daki kullanıcı; arka plan işlerinde (aktarım) işlemi onaylayan kişi; giriş öncesi işlemlerde
  (kayıt, şifre sıfırlama) ilgili hesap (`IAuditContext.ActAs`)
- **İlgili öğrenci** (`SubjectStudentId`): KVKK kapsamında "verilerime kim erişti / kim değiştirdi" sorusu tek sorguyla yanıtlanır
- **Değiştirilemezlik:** Veritabanı tetikleyicisi `AuditLogs` üzerinde UPDATE, DELETE ve TRUNCATE işlemlerini reddeder
  (uygulama hatasında veya doğrudan veritabanı bağlantısında bile)

## 11. E-posta
- Transactional outbox: e-posta, iş işlemiyle **aynı veritabanı işleminde** kuyruğa yazılır. İşlem başarısızsa e-posta da gitmez;
  e-posta sunucusu çökerse işlem yine tamamlanır ve e-posta 1, 2, 4, 8... dk aralıklarla yeniden denenir
- Arka plan servisi kuyruğu 5 sn'de bir işler; gönderilen e-postanın içeriği (bağlantı/token) silinir
- Gönderim yolu ayardan seçilir (`Email:Provider`): yerelde SMTP (Mailpit), canlıda **Brevo HTTP API'si** (Render'ın ücretsiz planı SMTP
  portlarını engeller). Var olamayan alan adlarına (`*.local`, `*.test`, `example.com`...) Brevo ile gönderim yapılmaz (demo hesapları)
- Sağlayıcının zaman aşımı da bir gönderim hatasıdır. Arka plan işleri bir hatayı yalnızca uygulama kapanırken "iptal" sayar;
  aksi halde hata servisten taşar ve .NET bütün uygulamayı durdururdu
- Şablonlar kullanıcıdan gelen tüm değerleri HTML-encode eder (e-postaya zararlı bağlantı enjekte edilemez)

## 12. Güvenlik başlıkları ve sınırlar
- API: `Content-Security-Policy: default-src 'none'`, `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy: no-referrer`, HSTS (canlıda)
- Frontend (nginx; canlıda aynı başlıklar `frontend/vercel.json`'da, `vercel.test.ts` ikisinin aynı olduğunu kontrol eder): sıkı CSP
  (yalnızca kendi sunucusundan script), `Permissions-Policy`, `Cross-Origin-Opener/Embedder/Resource-Policy`
  (başka sitelerle süreç ve kaynak paylaşımı yok), `X-Robots-Tag: noindex` + `robots.txt` (arama motorlarında listelenmez), sürüm bilgisi gizli
- Docker imajları root olmayan kullanıcıyla çalışır; web imajı nginx'in kararlı sürüm hattını kullanır ve derlemede işletim sistemi yamalarını alır
- **Hız sınırı:** giriş/kayıt/şifre uç noktaları IP başına dakikada 10, genel olarak kullanıcı başına dakikada 300 istek (`429` + `Retry-After`).
  IPv6 adresleri /64 bloğuyla sayılır (bir bağlantının elindeki milyarlarca adresle sınır atlatılamaz)
- **İstek boyutu:** gövde en fazla 1 MB (Kestrel + nginx, aşılınca `413`); sistemde dosya yükleme yoktur
- Reverse proxy arkasında gerçek istemci IP'si `X-Forwarded-For` ile alınır; nginx istemcinin gönderdiği değeri ezer (sahtelenemez)
- **Canlıda (Vercel → Render):** Vercel'in ara kodu (`frontend/middleware.ts`) her `/api` isteğine gizli bir anahtar ve Vercel'in doğruladığı
  kullanıcı IP'sini ekler. `ReverseProxy:SharedSecret` doluysa API bu anahtarı sabit sürede karşılaştırır, anahtarsız isteği
  `403 proxy.direct_access_denied` ile reddeder (Render adresine doğrudan erişim yok) ve IP'yi bu başlıktan alır. Tek istisna Render'ın
  sağlık kontrolüdür (`/api/health/live`, veritabanına dokunmaz). Ayrıntı: [CANLI.md](CANLI.md)
- Uygulama açılışta zorunlu ayarları doğrular; eksik/zayıf anahtarla hiç başlamaz

## 13. Kalite güvencesi
- `TreatWarningsAsErrors` + .NET kod analizörleri: uyarı bırakılmaz
- Merkezi paket yönetimi (`Directory.Packages.props`) + kilit dosyaları; bilinen açığı olan paket derlemeyi durdurur (NuGetAudit)
- Testler gerçek PostgreSQL üzerinde (Testcontainers); her kritik kural (özellikle yetki sınırları) testle korunur
- CI: derleme, migration kontrolü, API sözleşmesi kontrolü, testler (backend + frontend), lint, `npm audit`, Docker imajları ve bu imajlardan
  kurulan test sisteminde **uçtan uca testler** (Playwright + axe). Dependabot haftalık güncelleme önerir
- **Güvenlik taraması** (`security.yml`, her PR + haftalık): gitleaks (gizli bilgi), Trivy (imaj açıkları, Dockerfile), OWASP ZAP (çalışan sistem;
  haftalık aktif API taraması). Yeni bir ZAP uyarısı ya düzeltilir ya da gerekçesiyle `security/zap-kurallar.tsv`'ye yazılır.
  Sonuçlar, kabul edilen riskler ve yük testi: [GUVENLIK_TESTLERI.md](GUVENLIK_TESTLERI.md)
- GitHub'da `main` korumalı: silinemez, force push yapılamaz, değişiklikler yalnızca PR ile ve CI (backend, frontend, docker) ile
  güvenlik taraması (gitleaks, trivy, zap) yeşilken girer (Settings → Rules → Rulesets → "main-koruması"; taramalar 2026-10-11'de zorunlu oldu)
- Loglar canlıda JSON (log toplama sistemlerine hazır), her kayıtta `traceId`

## 14. Frontend
- **Teknoloji:** React + TypeScript + Vite, MUI (Türkçe yerelleştirme), React Router, TanStack Query, React Hook Form + Zod.
  Sayfalar ilk açıldıklarında yüklenir (ilk açılış küçük kalır)
- **Klasörler:** `api` (istemci, uç noktalar, üretilen tipler), `auth` (oturum, sayfa korumaları), `components` (ortak bileşenler),
  `features/<alan>` (ekranlar), `lib` (doğrulama, biçimlendirme, Türkçe etiketler)
- **Oturum:** Access token yalnızca bellekte tutulur (localStorage'a yazılmaz). Sayfa açılınca oturum refresh cookie ile geri yüklenir.
  401 gelince oturum bir kez yenilenir ve istek tekrarlanır. Refresh token tek kullanımlık olduğundan yenileme sekme içinde tek isteğe
  indirilir ve **sekmeler arasında Web Locks ile sıraya konur** (iki sekme aynı anda yenilerse biri oturumu düşürmesin).
  Bir sekmede çıkış yapılınca diğer sekmeler de çıkış yapar (BroadcastChannel)
- **Hareketsizlikte otomatik çıkış** (ortak bilgisayarlar için): 30 dk işlem yapılmazsa 1 dk önce uyarılır, sonra oturum kapatılır
  (refresh token sunucuda da iptal edilir). Tüm açık sekmelerdeki etkinlik sayılır. Süre derlemede `VITE_IDLE_TIMEOUT_MINUTES` ile değişir
- **Sayfa korumaları:** Giriş gerektiren sayfalar giriş sayfasına dönüş adresiyle yönlendirir (yalnızca uygulama içi adresler kabul edilir:
  açık yönlendirmeye karşı). İlk girişte şifre değiştirmeyen kullanıcı başka sayfaya geçemez. Rolü olmayan sayfada "yetkiniz yok" gösterilir.
  Bunlar yalnızca doğru ekranı göstermek içindir; **asıl yetki kontrolü backend'dedir**
- **Formlar:** Doğrulama kuralları backend ile aynıdır (TC kontrol hanesi, telefon biçimleri, şifre kuralları); kullanıcı hatayı göndermeden
  görür. Backend'in alan hataları (`errors`) ilgili alanın altına yazılır. Güncellemelerde son okunan `version` gönderilir;
  `409 concurrency.conflict` gelirse kayıt sessizce ezilmez, kullanıcıya "güncel hali yükle" seçeneği sunulur. Kaydedilmemiş değişiklik
  varken sayfadan ayrılmak isteyene sorulur
- **Hatalar:** Her hata kutusunda sunucunun Türkçe mesajı ve destek kodu (`traceId`) gösterilir; `429`'da bekleme süresi söylenir
- **KVKK (tarayıcı tarafı):** Kişisel veri tarayıcı depolamasına yazılmaz; sunucu verisi önbelleği yalnızca bellekte tutulur ve çıkışta
  temizlenir. Öğrenci listesindeki arama metni (TC olabilir) adres çubuğuna/tarayıcı geçmişine yazılmaz; diğer filtreler adres çubuğundadır.
  KVKK metni HTML olarak yorumlanmadan gösterilir (enjeksiyon yok)
- **E-posta bağlantıları:** `/eposta-dogrula`, `/sifre-sifirla`, `/davet` (`?userId=&token=`); giriş sayfası `/giris`
- **Testler:** Vitest + Testing Library; ekranlar gerçek sayfa yollarıyla çizilir, backend taklit edilir (`src/test/mockApi.ts`).
  Yetki sınırları, oturum yenileme, form hataları ve eşzamanlı düzenleme çakışması testlerle korunur.
  Ayrıca `e2e/` altında gerçek tarayıcı + gerçek sistemle uçtan uca testler (Playwright), erişilebilirlik taraması (axe, WCAG 2.1 AA)
  ve telefon görünümü denenir. Yeni bir ekran eklenince erişilebilirlik testindeki sayfa listesine de eklenmelidir

## 15. Canlı ortam
- Vercel (frontend + `/api` ara kodu) + Render (API, Docker) + Neon (PostgreSQL 17) + Brevo (e-posta); hepsi Frankfurt'ta, ücretsiz planlarda.
  Canlıda yalnızca demo veri bulunur (sunucular yurt dışında)
- Ayarlar kodda: `frontend/vercel.json`, `frontend/middleware.ts`, `render.yaml`. Gizli değerler yalnızca servis panellerinde
  (`scripts/canli-anahtarlar.ps1` repo dışındaki bir dosyaya üretir)
- Render yalnızca GitHub kontrolleri yeşilse yayınlar; sağlık kontrolü veritabanına dokunmaz (Neon uyuyabilsin)
- Veritabanı bağlantısı `SSL Mode=VerifyFull` + `Channel Binding=Require`; haftalık yerel yedek `scripts/neon-yedek.ps1`
- Kurulum, işletme, sınırlar ve sorun giderme: [CANLI.md](CANLI.md)
