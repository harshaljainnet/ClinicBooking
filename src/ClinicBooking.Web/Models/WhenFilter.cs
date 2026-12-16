namespace ClinicBooking.Web.Models;

/// <summary>The quick "when" choice on the Appointments page.</summary>
public enum WhenFilter
{
    Today,
    /// <summary>Tomorrow and every day after it.</summary>
    Upcoming,
    AllDates
}

public static class WhenFilters
{
    /// <summary>The whole days to ask the API for. A null end means no end. <paramref name="now"/> is clinic local time.</summary>
    public static (DateOnly? From, DateOnly? To) Range(WhenFilter when, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.DateTime);
        return when switch
        {
            WhenFilter.Today => (today, today),
            WhenFilter.Upcoming => (today.AddDays(1), null),
            _ => (null, null)
        };
    }

    public static string Text(WhenFilter when) => when switch
    {
        WhenFilter.Today => "Today",
        WhenFilter.Upcoming => "Upcoming (tomorrow onwards)",
        _ => "All dates"
    };
}
