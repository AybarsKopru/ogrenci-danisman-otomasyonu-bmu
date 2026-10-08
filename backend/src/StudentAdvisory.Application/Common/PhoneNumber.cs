namespace StudentAdvisory.Application.Common;

/// <summary>
/// Telefon numaralarını tek biçimde (E.164, ör. +905321234567) saklamak için normalleştirir.
/// "0532 123 45 67", "532-123-4567", "+90 (532) 123 45 67" hepsi aynı sonucu verir.
/// + ile başlayan yabancı numaralar da kabul edilir.
/// </summary>
public static class PhoneNumber
{
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();
        foreach (var c in trimmed)
        {
            if (!char.IsAsciiDigit(c) && c is not (' ' or '-' or '(' or ')' or '.' or '+'))
            {
                return false;
            }
        }

        var hasPlus = trimmed.StartsWith('+');
        if (trimmed.LastIndexOf('+') > 0)
        {
            return false;
        }

        var digits = new string([.. trimmed.Where(char.IsAsciiDigit)]);

        if (hasPlus)
        {
            if (digits.StartsWith("90", StringComparison.Ordinal))
            {
                return TryTurkish(digits[2..], out normalized);
            }

            if (digits.Length is >= 8 and <= 15)
            {
                normalized = "+" + digits;
                return true;
            }

            return false;
        }

        return digits.Length switch
        {
            12 when digits.StartsWith("90", StringComparison.Ordinal) => TryTurkish(digits[2..], out normalized),
            11 when digits[0] == '0' => TryTurkish(digits[1..], out normalized),
            10 => TryTurkish(digits, out normalized),
            _ => false,
        };
    }

    public static string Normalize(string input) =>
        TryNormalize(input, out var normalized)
            ? normalized
            : throw new ArgumentException("Geçersiz telefon numarası.", nameof(input));

    public static string? NormalizeOptional(string? input) =>
        string.IsNullOrWhiteSpace(input) ? null : Normalize(input);

    // Türkiye: alan kodu 2-5 ile başlar (sabit hat 2xx-4xx, cep 5xx), 10 hane
    private static bool TryTurkish(string nationalNumber, out string normalized)
    {
        if (nationalNumber.Length == 10 && nationalNumber[0] is >= '2' and <= '5')
        {
            normalized = "+90" + nationalNumber;
            return true;
        }

        normalized = string.Empty;
        return false;
    }
}
