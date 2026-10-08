using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace StudentAdvisory.Application.Common;

/// <summary>Sayfalı listelerin ortak parametreleri.</summary>
public interface IPagedQuery
{
    int Page { get; }
    int PageSize { get; }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public static class Paging
{
    public const int MaxPageSize = 100;

    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, IPagedQuery paging, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paging);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((paging.Page - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<T>(items, paging.Page, paging.PageSize, total);
    }

    public static PagedResult<TOut> Map<TIn, TOut>(this PagedResult<TIn> page, Func<TIn, TOut> map)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new PagedResult<TOut>([.. page.Items.Select(map)], page.Page, page.PageSize, page.TotalCount);
    }

    /// <summary>Sayfa numarası ve sayfa boyutu kuralları (tüm liste sorguları için).</summary>
    public static void AddPagingRules<T>(this AbstractValidator<T> validator)
        where T : IPagedQuery
    {
        ArgumentNullException.ThrowIfNull(validator);
        validator.RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithName("Sayfa");
        validator.RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize).WithName("Sayfa boyutu");
    }
}
