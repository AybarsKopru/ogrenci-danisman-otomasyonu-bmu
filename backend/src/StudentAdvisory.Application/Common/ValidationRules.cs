using System.Text.RegularExpressions;
using FluentValidation;
using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Application.Common;

/// <summary>Birden çok formda tekrar eden doğrulama kuralları.</summary>
public static partial class ValidationRules
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 256;

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule, int maxLength = NameMaxLength) =>
        rule.NotEmpty()
            .MaximumLength(maxLength)
            .Matches(PersonNamePattern())
            .WithMessage("'{PropertyName}' yalnızca harf, boşluk, kesme işareti (') ve tire (-) içerebilir.");

    public static IRuleBuilderOptions<T, string> NationalId<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Must(TurkishNationalId.IsValid)
            .WithMessage("'{PropertyName}' geçerli bir TC kimlik numarası değil.");

    public static IRuleBuilderOptions<T, string> Phone<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Must(value => PhoneNumber.TryNormalize(value, out _))
            .WithMessage("'{PropertyName}' geçerli bir telefon numarası değil (ör. 0532 123 45 67).");

    public static IRuleBuilderOptions<T, string?> OptionalPhone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => string.IsNullOrWhiteSpace(value) || PhoneNumber.TryNormalize(value, out _))
            .WithMessage("'{PropertyName}' geçerli bir telefon numarası değil (ör. 0532 123 45 67).");

    public static IRuleBuilderOptions<T, string> Email<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(EmailMaxLength).EmailAddress();

    public static IRuleBuilderOptions<T, string?> OptionalEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(EmailMaxLength).EmailAddress();

    /// <summary>Unicode harfle başlar; harf, boşluk, ' ve - içerebilir (ör. "Ayşe Nur", "O'Neil", "Kaya-Demir").</summary>
    [GeneratedRegex(@"^\p{L}[\p{L}\p{M} '\-\.]*$")]
    private static partial Regex PersonNamePattern();
}
