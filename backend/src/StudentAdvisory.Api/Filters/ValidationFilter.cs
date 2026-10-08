using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using StudentAdvisory.Api.Http;

namespace StudentAdvisory.Api.Filters;

/// <summary>
/// Controller'a gelen her istek gövdesini ve sorgu parametresini, varsa ona ait FluentValidation kurallarıyla
/// doğrular. Hata varsa istek iş katmanına hiç ulaşmadan 400 (ValidationProblemDetails) döner.
/// </summary>
public sealed class ValidationFilter : IAsyncActionFilter
{
    private static readonly string[] MalformedValueMessages = ["Değer okunamadı veya beklenen biçimde değil."];

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var errors = new Dictionary<string, List<string>>();
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                var key = ApiProblems.ToCamelCasePath(failure.PropertyName);
                if (!errors.TryGetValue(key, out var messages))
                {
                    errors[key] = messages = [];
                }

                messages.Add(failure.ErrorMessage);
            }
        }

        if (errors.Count > 0)
        {
            context.Result = ApiProblems.Validation(context.HttpContext, errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
            return;
        }

        await next();
    }

    /// <summary>
    /// JSON okunamadığında (yanlış tip, bozuk gövde) ASP.NET'in İngilizce mesajları yerine Türkçe yanıt üretir.
    /// </summary>
    public static IActionResult InvalidModelStateResponse(ActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => string.IsNullOrEmpty(entry.Key) || entry.Key == "request" ? "body" : ApiProblems.ToCamelCasePath(entry.Key.TrimStart('$', '.')),
                _ => MalformedValueMessages);

        return ApiProblems.Validation(context.HttpContext, errors, "request.malformed", "İstek gövdesi okunamadı. Alanların türlerini ve JSON biçimini kontrol edin.");
    }
}
