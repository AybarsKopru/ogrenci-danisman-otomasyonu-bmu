# Canlı ortamın gizli değerlerini üretir ve repo DIŞINDAKİ bir dosyaya yazar (ayrıntı: docs/CANLI.md).
# Değerler ekrana yazılmaz; dosyadan kopyalanıp Render ve Vercel panellerine yapıştırılır.
#
# Kullanım (proje klasöründe):
#   powershell -ExecutionPolicy Bypass -File scripts\canli-anahtarlar.ps1
#
# Dosya zaten varsa üzerine YAZILMAZ: ENCRYPTION_KEY kaybolursa şifreli veriler (TC, notlar) bir daha okunamaz.
param(
    [string]$Dosya = (Join-Path ([Environment]::GetFolderPath("MyDocuments")) "ogrenci-danisman-canli-anahtarlar.txt")
)

$ErrorActionPreference = "Stop"

if (Test-Path $Dosya) {
    throw "$Dosya zaten var. Canlıdaki anahtarlar bu dosyada olabilir; silmeden/üzerine yazmadan önce yedeklendiğinden emin olun."
}

$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()

function Rastgele-Bayt([int]$adet) {
    $bytes = New-Object byte[] $adet
    $rng.GetBytes($bytes)
    return $bytes
}

# Şifre kuralı: en az 10 karakter, büyük harf, küçük harf ve rakam (karışabilecek I, l, O, 0 kullanılmaz)
function Rastgele-Sifre([int]$uzunluk) {
    $harfler = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789"
    do {
        $sifre = -join (Rastgele-Bayt ($uzunluk * 2) | Where-Object { $_ -lt 228 } | Select-Object -First $uzunluk | ForEach-Object { $harfler[$_ % 57] })
    } until ($sifre.Length -eq $uzunluk -and $sifre -cmatch "[A-Z]" -and $sifre -cmatch "[a-z]" -and $sifre -match "[0-9]")
    return $sifre
}

$tarih = Get-Date -Format "yyyy-MM-dd HH:mm"
$icerik = @"
# Öğrenci Danışman Sistemi - canlı ortam gizli değerleri (üretildi: $tarih)
# BU DOSYAYI PAYLAŞMAYIN, REPOYA VE SOHBETLERE KOYMAYIN.
# Encryption__Key'i ayrıca güvenli bir yere (şifre yöneticisi, şifreli USB) yedekleyin: kaybolursa TC ve notlar okunamaz.

# --- Render (Environment) ---
Jwt__SigningKey=$([Convert]::ToBase64String((Rastgele-Bayt 48)))
Encryption__Key=$([Convert]::ToBase64String((Rastgele-Bayt 32)))
ReverseProxy__SharedSecret=$([Convert]::ToBase64String((Rastgele-Bayt 48)))
# İlk Admin girişinden (şifre değiştirildikten) sonra Render'dan silinir
Seed__AdminPassword=$(Rastgele-Sifre 20)
# Demo hesaplarının ortak şifresi (yetkili@demo.local, danisman1@demo.local ...): yalnızca denemesine izin verdiğiniz kişilere verin
Seed__DemoPassword=$(Rastgele-Sifre 16)

# --- Vercel (Settings -> Environment Variables, yalnızca Production) ---
# API_PROXY_SECRET, Render'daki ReverseProxy__SharedSecret ile AYNI değerdir
API_PROXY_SECRET=(yukarıdaki ReverseProxy__SharedSecret değeri)
"@

$klasor = Split-Path $Dosya -Parent
New-Item -ItemType Directory -Force $klasor | Out-Null
Set-Content -Path $Dosya -Value $icerik -Encoding UTF8
$rng.Dispose()
Write-Host "Gizli değerler üretildi: $Dosya"
Write-Host "Dosyayı açıp değerleri Render ve Vercel'e kopyalayın. Değerler ekrana yazdırılmadı."
