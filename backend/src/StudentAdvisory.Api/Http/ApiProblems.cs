using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Api.Http;

/// <summary>
/// Tüm hata yanıtları RFC 9457 "Problem Details" biçimindedir:
/// { type, title, status, detail, code, traceId, errors? }. "code" istemcinin hatayı tanıması,
/// "traceId" ise loglarda ilgili isteği bulmak içindir.
/// </summary>
public static class ApiProblems
{
    public static string TitleFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Gönderilen bilgilerde hata var.",
        StatusCodes.Status401Unauthorized => "Giriş yapmanız gerekiyor.",
        StatusCodes.Status403Forbidden => "Bu işlem için yetkiniz yok.",
        StatusCodes.Status404NotFound => "Kayıt bulunamadı.",
        StatusCodes.Status405MethodNotAllowed => "Bu işlem desteklenmiyor.",
        StatusCodes.Status409Conflict => "İşlem mevcut durumla çakışıyor.",
        StatusCodes.Status413PayloadTooLarge => "Gönderilen veri çok büyük.",
        StatusCodes.Status415UnsupportedMediaType => "Desteklenmeyen içerik türü.",
        StatusCodes.Status423Locked => "Hesap geçici olarak kilitli.",
        StatusCodes.Status429TooManyRequests => "Çok fazla istek gönderildi.",
        StatusCodes.Status503ServiceUnavailable => "Bağlı bir sisteme şu anda ulaşılamıyor.",
        _ => "Beklenmeyen bir hata oluştu.",
    };

    public static string DefaultCodeFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "request.invalid",
        StatusCodes.Status401Unauthorized => "auth.unauthenticated",
        StatusCodes.Status403Forbidden => "auth.forbidden",
        StatusCodes.Status404NotFound => "resource.not_found",
        StatusCodes.Status405MethodNotAllowed => "request.method_not_allowed",
        StatusCodes.Status409Conflict => "conflict",
        StatusCodes.Status429TooManyRequests => "rate_limit.exceeded",
        >= 500 => "server.error",
        _ => "request.failed",
    };

    public static int StatusFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Locked => StatusCodes.Status423Locked,
        ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };

    /// <summary>İş katmanından dönen hatayı HTTP yanıtına çevirir.</summary>
    public static ObjectResult FromError(HttpContext httpContext, Error error)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(error);

        var status = StatusFor(error.Type);
        ProblemDetails problem = error.Type == ErrorType.Validation
            ? new ValidationProblemDetails(error.FieldErrors?.ToDictionary(e => e.Key, e => e.Value) ?? new Dictionary<string, string[]>())
            : new ProblemDetails();

        problem.Status = status;
        problem.Title = TitleFor(status);
        problem.Detail = error.Message;
        problem.Type = $"https://httpstatuses.io/{status}";
        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = TraceId(httpContext);

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    /// <summary>Alan bazlı doğrulama hatalarından 400 yanıtı üretir.</summary>
    public static ObjectResult Validation(HttpContext httpContext, IDictionary<string, string[]> errors, string code = "request.invalid", string? detail = null)
    {
        var error = new Error(ErrorType.Validation, code, detail ?? "Lütfen işaretli alanları düzeltin.")
        {
            FieldErrors = errors.ToDictionary(e => e.Key, e => e.Value),
        };
        return FromError(httpContext, error);
    }

    public static string TraceId(HttpContext httpContext) => Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;

    /// <summary>"Personal.FirstName" / "Contact.Guardians[0].Phone" → "personal.firstName" / "contact.guardians[0].phone"</summary>
    public static string ToCamelCasePath(string propertyPath)
    {
        ArgumentNullException.ThrowIfNull(propertyPath);
        return string.Join('.', propertyPath.Split('.').Select(segment =>
        {
            var bracket = segment.IndexOf('[', StringComparison.Ordinal);
            var name = bracket >= 0 ? segment[..bracket] : segment;
            var suffix = bracket >= 0 ? segment[bracket..] : string.Empty;
            return JsonNamingPolicy.CamelCase.ConvertName(name) + suffix;
        }));
    }
}

public static class ResultHttpExtensions
{
    public static ActionResult<T> ToActionResult<T>(this ControllerBase controller, Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? controller.Ok(result.Value) : ApiProblems.FromError(controller.HttpContext, result.Error!);
    }

    public static ActionResult ToNoContent(this ControllerBase controller, Result result)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? controller.NoContent() : ApiProblems.FromError(controller.HttpContext, result.Error!);
    }

    public static ActionResult Failure(this ControllerBase controller, Error error)
    {
        ArgumentNullException.ThrowIfNull(controller);
        return ApiProblems.FromError(controller.HttpContext, error);
    }
}
