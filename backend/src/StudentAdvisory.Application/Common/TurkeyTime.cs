namespace StudentAdvisory.Application.Common;

/// <summary>Kullanıcıya gösterilen tarih/saatler Türkiye saatine (UTC+3) çevrilir; veritabanında her zaman UTC tutulur.</summary>
public static class TurkeyTime
{
    private static readonly TimeZoneInfo Zone = FindZone();

    public static DateTimeOffset ToLocal(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, Zone);

    private static TimeZoneInfo FindZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            // Saat dilimi verisi olmayan ortamlarda: Türkiye 2016'dan beri yıl boyu UTC+3
            return TimeZoneInfo.CreateCustomTimeZone("Turkey", TimeSpan.FromHours(3), "Türkiye", "Türkiye");
        }
    }
}
