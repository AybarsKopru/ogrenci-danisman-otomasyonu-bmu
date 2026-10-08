namespace StudentAdvisory.Application.Common;

/// <summary>
/// SQL LIKE aramaları için kalıp üretir. Kullanıcının yazdığı % ve _ karakterleri joker olarak değil,
/// düz metin olarak aranır (ör. "%" yazan biri tüm kayıtları getiremez).
/// </summary>
public static class LikePattern
{
    public const string EscapeCharacter = "\\";

    public static string Contains(string term)
    {
        ArgumentNullException.ThrowIfNull(term);
        var escaped = term
            .Replace(EscapeCharacter, EscapeCharacter + EscapeCharacter, StringComparison.Ordinal)
            .Replace("%", EscapeCharacter + "%", StringComparison.Ordinal)
            .Replace("_", EscapeCharacter + "_", StringComparison.Ordinal);
        return $"%{escaped}%";
    }
}
