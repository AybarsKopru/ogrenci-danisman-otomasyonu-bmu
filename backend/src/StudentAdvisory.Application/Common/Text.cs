using System.Text.RegularExpressions;

namespace StudentAdvisory.Application.Common;

public static partial class Text
{
    /// <summary>Baştaki/sondaki boşlukları siler, aradaki çoklu boşlukları teke indirir.</summary>
    public static string Clean(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return MultipleSpaces().Replace(value.Trim(), " ");
    }

    public static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Clean(value);

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpaces();
}
