using System.ComponentModel.DataAnnotations;

namespace ClinicBooking.Appointments.Application;

/// <summary>One page of a list, and how many rows there are in all.</summary>
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize)
{
    public PagedResult<TOut> Select<TOut>(Func<T, TOut> map) => new(Items.Select(map).ToList(), Total, Page, PageSize);
}

/// <summary>
/// Which page of a list is asked for. It is bound from the query string,
/// so a wrong value is answered with a 400 and a message a user can read.
/// </summary>
public abstract class PageRequest
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    /// <summary>The first page is 1.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "The page number must be 1 or more.")]
    public int Page { get; set; } = 1;

    [Range(1, MaxPageSize, ErrorMessage = "The page size must be between 1 and 100.")]
    public int PageSize { get; set; } = DefaultPageSize;

    public bool Descending { get; set; }

    /// <summary>How many rows come before this page. A long, so that a huge page number cannot overflow.</summary>
    public long RowsBefore => Math.Max(0L, ((long)Page - 1) * PageSize);
}
