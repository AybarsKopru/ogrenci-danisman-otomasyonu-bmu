namespace StudentAdvisory.Domain.Common;

/// <summary>
/// TC kimlik numarası (ve aynı algoritmayı kullanan 99 ile başlayan yabancı kimlik numarası) kuralları.
/// 11 hane, ilk hane 0 olamaz; 10. ve 11. haneler ilk hanelerden hesaplanan kontrol haneleridir.
/// </summary>
public static class TurkishNationalId
{
    public const int Length = 11;

    public static bool IsValid(string? value)
    {
        if (value is null || value.Length != Length || value[0] == '0')
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        var (tenth, eleventh) = ComputeCheckDigits(value.AsSpan(0, 9));
        return value[9] - '0' == tenth && value[10] - '0' == eleventh;
    }

    /// <summary>İlk 9 haneye kontrol hanelerini ekleyerek geçerli bir numara üretir (test ve demo verisi için).</summary>
    public static string Complete(string firstNineDigits)
    {
        ArgumentNullException.ThrowIfNull(firstNineDigits);
        if (firstNineDigits.Length != 9 || firstNineDigits[0] == '0' || !firstNineDigits.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("İlk 9 hane, 0 ile başlamayan rakamlardan oluşmalı.", nameof(firstNineDigits));
        }

        var (tenth, eleventh) = ComputeCheckDigits(firstNineDigits);
        return $"{firstNineDigits}{tenth}{eleventh}";
    }

    /// <summary>Ekranda gösterim için maskeler: 12*******34</summary>
    public static string Mask(string? value) =>
        value is { Length: Length } ? $"{value[..2]}*******{value[^2..]}" : "***********";

    private static (int Tenth, int Eleventh) ComputeCheckDigits(ReadOnlySpan<char> firstNine)
    {
        var oddSum = 0;
        var evenSum = 0;
        for (var i = 0; i < 9; i++)
        {
            var digit = firstNine[i] - '0';
            if (i % 2 == 0)
            {
                oddSum += digit;
            }
            else
            {
                evenSum += digit;
            }
        }

        var tenth = (((oddSum * 7) - evenSum) % 10 + 10) % 10;
        var eleventh = (oddSum + evenSum + tenth) % 10;
        return (tenth, eleventh);
    }
}
