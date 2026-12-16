using System.Globalization;

namespace ClinicBooking.Web.Services;

/// <summary>Builds the "?a=1&amp;b=2" part of an address. Empty values are left out and the rest is escaped.</summary>
public static class QueryString
{
    public static string Build(params (string Name, object? Value)[] parameters)
    {
        var parts = parameters
            .Select(p => (p.Name, Text: Format(p.Value)))
            .Where(p => p.Text is not null)
            .Select(p => $"{p.Name}={Uri.EscapeDataString(p.Text!)}");

        var query = string.Join("&", parts);
        return query.Length == 0 ? "" : "?" + query;
    }

    private static string? Format(object? value) => value switch
    {
        null => null,
        string text => string.IsNullOrWhiteSpace(text) ? null : text.Trim(),
        bool flag => flag ? "true" : "false",
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
}
