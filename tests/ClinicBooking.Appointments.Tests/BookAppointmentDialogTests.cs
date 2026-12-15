using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using ClinicBooking.Web.Components.Pages;
using ClinicBooking.Web.Models;
using ClinicBooking.Web.Services;

namespace ClinicBooking.Appointments.Tests;

/// <summary>
/// The booking dialog of the Web app. It is driven through reflection, without rendering,
/// so that no UI test package is needed.
/// </summary>
public class BookAppointmentDialogTests
{
    private const string Refusal = "The patient already has an appointment at that time.";

    [Fact]
    public async Task A_refused_booking_keeps_its_message_after_the_free_times_reload()
    {
        var dialog = new BookAppointmentDialog();
        var http = new HttpClient(new RefusingApi()) { BaseAddress = new Uri("https://localhost/") };
        Set(dialog, "AppointmentsApi", new AppointmentsApiClient(http));
        Set(dialog, "_doctor", new DoctorDto(2, "Meera", "Iyer", "Cardiology", "MD", "meera@dummyclinicappdemo.com", null, 10, 800, true));
        Set(dialog, "_patient", new PatientDto(1, "Ravi", "Kumar", "ravi@dummyclinicappdemo.com", null, new DateOnly(1990, 1, 1), "Male", null));
        Set(dialog, "_date", BookingFixture.Tomorrow9.Date);
        Set(dialog, "_slot", BookingFixture.Tomorrow9);

        await (Task)((MethodInfo)Member("SaveAsync")).Invoke(dialog, null)!;

        Assert.Equal(Refusal, Get(dialog, "_error"));
    }

    private static MemberInfo Member(string name) =>
        typeof(BookAppointmentDialog).GetMember(name, BindingFlags.Instance | BindingFlags.NonPublic).Single();

    private static void Set(BookAppointmentDialog dialog, string name, object value)
    {
        switch (Member(name))
        {
            case FieldInfo field: field.SetValue(dialog, value); break;
            case PropertyInfo property: property.SetValue(dialog, value); break;
        }
    }

    private static object? Get(BookAppointmentDialog dialog, string name) =>
        ((FieldInfo)Member(name)).GetValue(dialog);

    /// <summary>Refuses every booking, and lists the free times successfully.</summary>
    private sealed class RefusingApi : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(request.Method == HttpMethod.Post
                ? new HttpResponseMessage(HttpStatusCode.Conflict) { Content = JsonContent.Create(new { detail = Refusal }) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { BookingFixture.Tomorrow9 }) });
    }
}
