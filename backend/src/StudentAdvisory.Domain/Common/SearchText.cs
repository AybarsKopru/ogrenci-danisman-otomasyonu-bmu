using System.Text;

namespace StudentAdvisory.Domain.Common;

/// <summary>
/// Arama için metni sadeleştirir: küçük harfe çevirir ve Türkçe karakterleri ASCII karşılığına indirger
/// (ç→c, ğ→g, ı/İ→i, ö→o, ş→s, ü→u). Böylece "ÇELİK", "çelik" ve "celik" aynı sonucu bulur.
/// </summary>
public static class SearchText
{
    public static string Fold(params string?[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        var builder = new StringBuilder();
        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part))
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            foreach (var c in part.Trim())
            {
                builder.Append(FoldChar(c));
            }
        }

        return builder.ToString();
    }

    private static char FoldChar(char c) => c switch
    {
        'ç' or 'Ç' => 'c',
        'ğ' or 'Ğ' => 'g',
        'ı' or 'I' or 'İ' or 'i' => 'i',
        'ö' or 'Ö' => 'o',
        'ş' or 'Ş' => 's',
        'ü' or 'Ü' => 'u',
        'â' or 'Â' => 'a',
        'î' or 'Î' => 'i',
        'û' or 'Û' => 'u',
        _ => char.ToLowerInvariant(c),
    };
}
