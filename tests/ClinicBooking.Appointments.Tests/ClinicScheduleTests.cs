using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Tests;

public class ClinicScheduleTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 2);
    private static readonly DateOnly Saturday = new(2026, 12, 5);
    private static readonly DateOnly Sunday = new(2026, 12, 6);

    [Fact]
    public void A_working_day_has_sixteen_half_hour_slots_from_nine_to_half_past_four()
    {
        var slots = ClinicSchedule.SlotsOf(Wednesday).ToList();

        Assert.Equal(16, slots.Count);
        Assert.Equal(new DateTime(2026, 12, 2, 9, 0, 0), slots.First());
        Assert.Equal(new DateTime(2026, 12, 2, 16, 30, 0), slots.Last());
    }

    [Theory]
    [MemberData(nameof(Weekend))]
    public void Weekends_have_no_slots(DateOnly day)
    {
        Assert.Empty(ClinicSchedule.SlotsOf(day));
    }

    public static TheoryData<DateOnly> Weekend => new() { Saturday, Sunday };

    [Theory]
    [InlineData(9, 0)]
    [InlineData(12, 30)]
    [InlineData(16, 30)]
    public void Slots_on_the_grid_inside_opening_hours_are_valid(int hour, int minute)
    {
        Assert.True(ClinicSchedule.IsValidSlot(new DateTime(2026, 12, 2, hour, minute, 0)));
    }

    [Theory]
    [InlineData(8, 30)]   // before opening
    [InlineData(17, 0)]   // a slot starting at closing time would end after closing
    [InlineData(9, 15)]   // not on the 30-minute grid
    [InlineData(23, 0)]
    public void Slots_outside_the_grid_or_opening_hours_are_invalid(int hour, int minute)
    {
        Assert.False(ClinicSchedule.IsValidSlot(new DateTime(2026, 12, 2, hour, minute, 0)));
    }

    [Fact]
    public void A_start_time_with_seconds_is_not_on_the_grid()
    {
        Assert.False(ClinicSchedule.IsValidSlot(new DateTime(2026, 12, 2, 9, 0, 30)));
    }

    [Fact]
    public void Weekend_times_are_invalid_even_on_the_grid()
    {
        Assert.False(ClinicSchedule.IsValidSlot(new DateTime(2026, 12, 5, 10, 0, 0)));
    }

    [Fact]
    public void An_appointment_ends_one_slot_after_it_starts()
    {
        var appointment = new Appointment
        {
            DoctorName = "A", PatientName = "B", StartsAt = new DateTime(2026, 12, 2, 9, 0, 0)
        };

        Assert.Equal(new DateTime(2026, 12, 2, 9, 30, 0), appointment.EndsAt);
    }
}
