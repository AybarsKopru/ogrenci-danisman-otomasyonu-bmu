using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Api.Http;

/// <summary>
/// Beklenen istisnaları anlamlı HTTP yanıtlarına çevirir. Diğer tüm hatalar 500 olarak döner ve
/// kullanıcıya hiçbir teknik ayrıntı (yığın izi, SQL) gösterilmez; ayrıntılar yalnızca loglara yazılır.
/// </summary>
public sealed class KnownExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        (int Status, string Code, string Detail)? mapped = exception switch
        {
            DomainRuleException rule => (StatusCodes.Status409Conflict, rule.Code, rule.Message),

            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "concurrency.conflict",
                "Kayıt siz düzenlerken başka biri tarafından değiştirildi. Lütfen sayfayı yenileyip tekrar deneyin."),

            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => (
                StatusCodes.Status409Conflict,
                "conflict.duplicate",
                "Aynı bilgilerle başka bir kayıt var veya işlem aynı anda iki kez yapıldı. Lütfen sayfayı yenileyip kontrol edin."),

            BadHttpRequestException badRequest => (badRequest.StatusCode, "request.invalid", "İstek okunamadı."),

            _ => null,
        };

        if (mapped is not { } problem)
        {
            return false;
        }

        httpContext.Response.StatusCode = problem.Status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = problem.Status,
                Title = ApiProblems.TitleFor(problem.Status),
                Detail = problem.Detail,
                Extensions = { ["code"] = problem.Code },
            },
        });
    }
}
