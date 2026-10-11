# Canlı veritabanının (Neon) yerel yedeğini alır. Haftada bir çalıştırılması önerilir (ayrıntı: docs/CANLI.md).
# Neon'un ücretsiz planı yalnızca son 6 saate geri dönebilir; daha eski bir hatadan kurtulmanın yolu bu yedeklerdir.
#
# Kullanım (proje klasöründe, Docker Desktop açıkken):
#   powershell -ExecutionPolicy Bypass -File scripts\neon-yedek.ps1
# Neon bağlantı adresi sorulur (Neon → Connect → "postgresql://..."); ekrana ve komut geçmişine yazılmaz.
#
# DİKKAT: Yedek kişisel veri içerir (ad, iletişim bilgileri). Repoya koymayın, paylaşmayın.
# TC kimlik no ve danışman notları yedekte de şifrelidir; geri yüklemek için ENCRYPTION_KEY gerekir.
param(
    [string]$YedekKlasoru = (Join-Path ([Environment]::GetFolderPath("MyDocuments")) "ogrenci-danisman-yedekler")
)

$ErrorActionPreference = "Stop"

$guvenli = Read-Host "Neon bağlantı adresi (postgresql://...)" -AsSecureString
$adres = [System.Net.NetworkCredential]::new("", $guvenli).Password
if (-not $adres.StartsWith("postgresql://") -and -not $adres.StartsWith("postgres://")) {
    throw "Bağlantı adresi postgresql:// ile başlamalı (Neon → Connect ekranındaki adres)."
}

New-Item -ItemType Directory -Force $YedekKlasoru | Out-Null
$dosyaAdi = "neon-" + (Get-Date -Format "yyyy-MM-dd-HHmm") + ".dump"

# Bağlantı adresi komut satırına yazılmasın diye geçici bir dosyadan okunur ve hemen silinir
$ortamDosyasi = New-TemporaryFile
try {
    Set-Content -Path $ortamDosyasi -Value "DATABASE_URL=$adres" -Encoding ascii
    docker run --rm --env-file $ortamDosyasi -v "${YedekKlasoru}:/yedek" postgres:17-alpine `
        sh -c 'pg_dump "$DATABASE_URL" --format=custom --no-owner --no-privileges --file="/yedek/$0"' $dosyaAdi
    if ($LASTEXITCODE -ne 0) {
        throw "Yedek alınamadı (pg_dump çıkış kodu $LASTEXITCODE)."
    }
}
finally {
    Remove-Item $ortamDosyasi -Force -ErrorAction SilentlyContinue
}

$yedek = Get-Item (Join-Path $YedekKlasoru $dosyaAdi)
Write-Host ("Yedek alındı: {0} ({1:N0} KB)" -f $yedek.FullName, ($yedek.Length / 1KB))
