using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;

namespace ClinicBooking.Appointments.Tests;

/// <summary>Two bookings arrive together: both pass the checks, and a unique index stops the second one at the save.</summary>
public class SlotClashTests
{
    [Theory]
    [InlineData(SlotClash.Doctor, BookingError.DoctorBusy, "That time was just taken. Please choose another time.")]
    [InlineData(SlotClash.Patient, BookingError.PatientBusy, "The patient already has an appointment at that time.")]
    public async Task A_clash_found_while_saving_names_who_is_busy(SlotClash clash, BookingError error, string message)
    {
        var service = new AppointmentService(new ClashingRepository(clash), new FakeDoctorsClient(),
            new FakePatientsClient(), new FixedClock(BookingFixture.Now));

        var outcome = await service.BookAsync(1, 1, BookingFixture.Tomorrow9, reason: null, CancellationToken.None);

        Assert.False(outcome.Succeeded);
        Assert.Equal(error, outcome.Error);
        Assert.Equal(message, outcome.Message);
    }

    [Theory]
    [InlineData("UX_Appointments_Doctor_Slot", SlotClash.Doctor)]
    [InlineData("UX_Appointments_Patient_Slot", SlotClash.Patient)]
    [InlineData("PK_Appointments", null)]
    public void The_clash_is_read_from_the_index_named_by_SQL_Server(string index, SlotClash? expected)
    {
        var message = $"Cannot insert duplicate key row in object 'appointments.Appointments' with unique index '{index}'.";

        Assert.Equal(expected, AppointmentRepository.SlotClashOf(message));
    }

    /// <summary>Looks free when asked, then refuses the save. Nothing else is used by booking.</summary>
    private sealed class ClashingRepository(SlotClash clash) : IAppointmentRepository
    {
        public Task<bool> IsDoctorBusyAsync(int doctorId, DateTime startsAt, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> IsPatientBusyAsync(int patientId, DateTime startsAt, CancellationToken ct) => Task.FromResult(false);
        public Task AddAsync(Appointment appointment, CancellationToken ct) => throw new SlotTakenException(clash);

        public Task<PagedResult<Appointment>> ListAsync(AppointmentListRequest request, CancellationToken ct) => throw new NotSupportedException();
        public Task<Appointment?> GetAsync(int id, CancellationToken ct) => throw new NotSupportedException();
        public Task<Appointment?> GetForUpdateAsync(int id, CancellationToken ct) => throw new NotSupportedException();
        public Task<List<DateTime>> GetBookedTimesAsync(int doctorId, DateOnly day, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountScheduledAfterAsync(int? doctorId, int? patientId, DateTime after, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountScheduledOnAsync(DateOnly day, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountScheduledFromAsync(DateTime from, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> DeleteAllAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task SaveChangesAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<List<Appointment>> GetScheduledForUpdateAsync(int doctorId, IReadOnlyCollection<DateOnly> days, DateTime after, CancellationToken ct) => throw new NotSupportedException();
    }
}
