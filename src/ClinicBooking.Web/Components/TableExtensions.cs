using MudBlazor;

namespace ClinicBooking.Web.Components;

/// <summary>What the pages do to a table that loads one page at a time from an API.</summary>
public static class TableExtensions
{
    /// <summary>Shows the first page again. For when a search or filter changed, so the old page number means nothing.</summary>
    public static Task ShowFirstPageAsync<T>(this MudTable<T> table)
    {
        if (table.CurrentPage == 0)
            return table.ReloadServerData();

        table.NavigateTo(0); // loads the page too
        return Task.CompletedTask;
    }

    /// <summary>
    /// Loads the page again after one of its rows was deleted. When that was the only row of a page after the first,
    /// the page before is shown instead of an empty one.
    /// </summary>
    public static Task ReloadAfterDeleteAsync<T>(this MudTable<T> table, int rowsShown)
    {
        if (rowsShown > 1 || table.CurrentPage == 0)
            return table.ReloadServerData();

        table.NavigateTo(table.CurrentPage - 1); // loads the page too
        return Task.CompletedTask;
    }
}
