using System.Diagnostics.CodeAnalysis;

namespace StudentAdvisory.Application.Common;

public enum ErrorType
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    Locked,

    /// <summary>Dış bir sisteme (ör. okul öğrenci bilgi sistemi) ulaşılamadı.</summary>
    Unavailable,
}

/// <summary>
/// Bir işlemin neden başarısız olduğunu anlatır. <see cref="Code"/> istemcinin hatayı programatik olarak
/// tanıması içindir (ör. "student.not_found"), <see cref="Message"/> kullanıcıya gösterilecek Türkçe metindir.
/// </summary>
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Kod yalnızca C# ile kullanılıyor; 'Error' VB anahtar sözcüğü.")]
public sealed record Error(ErrorType Type, string Code, string Message)
{
    /// <summary>Alan bazlı doğrulama hataları (alan adı → mesajlar). Yalnızca <see cref="ErrorType.Validation"/> için.</summary>
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public static Error Validation(string code, string message) => new(ErrorType.Validation, code, message);

    public static Error Validation(string code, string field, string message) =>
        new(ErrorType.Validation, code, message) { FieldErrors = new Dictionary<string, string[]> { [field] = [message] } };

    public static Error Unauthorized(string code, string message) => new(ErrorType.Unauthorized, code, message);

    public static Error Forbidden(string code, string message) => new(ErrorType.Forbidden, code, message);

    public static Error NotFound(string code, string message) => new(ErrorType.NotFound, code, message);

    public static Error Conflict(string code, string message) => new(ErrorType.Conflict, code, message);

    public static Error Locked(string code, string message) => new(ErrorType.Locked, code, message);

    public static Error Unavailable(string code, string message) => new(ErrorType.Unavailable, code, message);
}

/// <summary>
/// İşlem sonucu. Beklenen hatalar (bulunamadı, yetkisiz, çakışma...) istisna fırlatılmadan bu tiple döner;
/// API katmanı bunları standart HTTP hata yanıtlarına (RFC 9457 ProblemDetails) çevirir.
/// </summary>
public class Result
{
    protected Result(Error? error)
    {
        Error = error;
    }

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result(error);
    }

    public static Result<T> Success<T>(T value) => new(value, null);

    public static Result<T> Failure<T>(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(default, error);
    }

    public static implicit operator Result(Error error) => Failure(error);

    public static Result FromError(Error error) => Failure(error);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    internal Result(T? value, Error? error)
        : base(error)
    {
        _value = value;
    }

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("Başarısız bir sonucun değeri okunamaz.");

#pragma warning disable CA2225 // Adlandırılmış alternatifler Result.Success<T>/Result.Failure<T> olarak mevcut
    public static implicit operator Result<T>(T value) => new(value, null);

    public static implicit operator Result<T>(Error error) => new(default, error ?? throw new ArgumentNullException(nameof(error)));
#pragma warning restore CA2225
}
