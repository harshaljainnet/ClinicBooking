using ClinicBooking.Web.Models;

namespace ClinicBooking.Appointments.Tests;

/// <summary>The Today / Upcoming choice on the Appointments page and the days it asks the API for.</summary>
public class WhenFilterTests
{
    private static DateTimeOffset At(string time) => new(DateTime.Parse(time));

    // Positive
    [Theory]
    [InlineData("2026-12-01 10:00", "2026-12-01")]
    [InlineData("2026-12-01 00:00", "2026-12-01")] // just after midnight
    [InlineData("2026-12-01 23:59", "2026-12-01")] // just before midnight
    public void Today_is_one_whole_day(string now, string day)
    {
        Assert.Equal((DateOnly.Parse(day), DateOnly.Parse(day)), Tuple(WhenFilters.Range(WhenFilter.Today, At(now))));
    }

    // Positive: tomorrow onwards, with no end.
    [Theory]
    [InlineData("2026-12-01 10:00", "2026-12-02")]
    [InlineData("2026-12-31 23:59", "2027-01-01")] // year rollover
    [InlineData("2026-02-28 08:00", "2026-03-01")] // month rollover
    [InlineData("2028-02-28 08:00", "2028-02-29")] // leap day
    public void Upcoming_starts_tomorrow_and_has_no_end(string now, string from)
    {
        var (start, end) = WhenFilters.Range(WhenFilter.Upcoming, At(now));

        Assert.Equal(DateOnly.Parse(from), start);
        Assert.Null(end);
    }

    // Edge case: All dates adds no filter.
    [Fact]
    public void All_dates_has_no_range()
    {
        Assert.Equal((null, null), Tuple(WhenFilters.Range(WhenFilter.AllDates, At("2026-12-01 10:00"))));
    }

    // Positive
    [Fact]
    public void Each_choice_has_a_readable_name()
    {
        Assert.Equal(["Today", "Upcoming (tomorrow onwards)", "All dates"], Enum.GetValues<WhenFilter>().Select(WhenFilters.Text));
    }

    // Positive: what the Home page links to is what the Appointments page reads back.
    [Theory]
    [InlineData(WhenFilter.Today, "appointments?when=today")]
    [InlineData(WhenFilter.Upcoming, "appointments?when=upcoming")]
    [InlineData(WhenFilter.AllDates, "appointments?when=alldates")]
    public void The_links_are_read_back_as_the_same_choice(WhenFilter when, string link)
    {
        Assert.Equal(link, WhenFilters.Link(when));
        Assert.Equal(when, WhenFilters.Parse(link["appointments?when=".Length..]));
    }

    // Edge case: case and spaces do not matter; anything unknown gives no choice, so the page keeps its default.
    [Theory]
    [InlineData("TODAY", WhenFilter.Today)]
    [InlineData(" Upcoming ", WhenFilter.Upcoming)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("tomorrow", null)]
    [InlineData("7", null)]   // a number is not a choice
    [InlineData("-1", null)]
    public void Reading_the_address_value(string? text, WhenFilter? expected)
    {
        Assert.Equal(expected, WhenFilters.Parse(text));
    }

    private static (DateOnly?, DateOnly?) Tuple((DateOnly? From, DateOnly? To) range) => (range.From, range.To);
}
