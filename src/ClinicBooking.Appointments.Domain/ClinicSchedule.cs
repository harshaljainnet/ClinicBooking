namespace ClinicBooking.Appointments.Domain;

/// <summary>The clinic's opening hours and slot grid: 30-minute slots, 09:00 to 17:00, Monday to Friday, booked up to 90 days ahead.</summary>
public static class ClinicSchedule
{
    public const int SlotMinutes = 30;
    public const int MaxDaysAhead = 90;
    public static readonly TimeOnly Opens = new(9, 0);
    public static readonly TimeOnly Closes = new(17, 0);

    public static bool IsWorkingDay(DateOnly day) => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    /// <summary>The latest day that can be booked. The whole day counts, whatever the time is now.</summary>
    public static DateOnly LastBookableDay(DateOnly today) => today.AddDays(MaxDaysAhead);

    /// <summary>All slot start times of a day. Empty on weekends.</summary>
    public static IEnumerable<DateTime> SlotsOf(DateOnly day)
    {
        if (!IsWorkingDay(day)) yield break;

        for (var time = Opens; time.AddMinutes(SlotMinutes) <= Closes; time = time.AddMinutes(SlotMinutes))
            yield return day.ToDateTime(time);
    }

    public static bool IsValidSlot(DateTime start) =>
        SlotsOf(DateOnly.FromDateTime(start)).Contains(start);
}
