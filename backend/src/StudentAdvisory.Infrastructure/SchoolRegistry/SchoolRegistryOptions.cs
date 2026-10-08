namespace StudentAdvisory.Infrastructure.SchoolRegistry;

public enum SchoolRegistryProvider
{
    /// <summary>Deneme verisi üretir (okulun API'si bağlanana kadar). Canlıda kullanılmamalı.</summary>
    Mock,
}

/// <summary>
/// Okulun öğrenci bilgi sistemi bağlantı ayarları. Okul API anahtarını verdiğinde <c>Provider</c>'a "Http" eklenecek;
/// <see cref="BaseUrl"/> ve <see cref="ApiKey"/> yalnızca .env / ortam değişkeninden gelir.
/// </summary>
public sealed class SchoolRegistryOptions
{
    public const string SectionName = "SchoolRegistry";

    public SchoolRegistryProvider Provider { get; set; } = SchoolRegistryProvider.Mock;

    /// <summary>Okul API'sinin adresi (ör. https://obs.okul.edu.tr/api/).</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Okulun verdiği API anahtarı. Gizli bilgidir: yalnızca .env'de tutulur.</summary>
    public string? ApiKey { get; set; }

    /// <summary>API anahtarının gönderileceği HTTP başlığı.</summary>
    public string ApiKeyHeaderName { get; set; } = "X-Api-Key";

    public int TimeoutSeconds { get; set; } = 30;
}
