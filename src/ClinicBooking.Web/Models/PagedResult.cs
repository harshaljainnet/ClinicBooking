namespace ClinicBooking.Web.Models;

/// <summary>One page of a list from an API, and how many rows there are in all. <c>Page</c> starts at 1.</summary>
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);
