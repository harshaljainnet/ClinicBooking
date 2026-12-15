using System.Net;
using System.Text.Json;
using ClinicBooking.Web.Models;
using ClinicBooking.Web.Services;

namespace ClinicBooking.Appointments.Tests;

/// <summary>The Web app's side of no-show and cancelling: what the buttons allow, and what is sent to the API.</summary>
public class WebAppointmentTests
{
    private static AppointmentDto Appointment(AppointmentStatus status, DateTime startsAt, CancelledBy? by = null, string? why = null) =>
        new(1, 1, "Sarah Mitchell", 1, "Olivia Bennett", startsAt, startsAt.AddMinutes(30), status, null, by, why);

    // ---- which buttons show ----

    // Positive
    [Fact]
    public void A_scheduled_appointment_that_has_started_can_be_marked_no_show_but_not_cancelled()
    {
        var appointment = Appointment(AppointmentStatus.Scheduled, DateTime.Now.AddHours(-1));

        Assert.True(appointment.CanMarkNoShow);
        Assert.False(appointment.CanCancel);
        Assert.False(appointment.CanReschedule);
    }

    // Negative
    [Fact]
    public void A_scheduled_appointment_in_the_future_cannot_be_marked_no_show_but_can_be_cancelled()
    {
        var appointment = Appointment(AppointmentStatus.Scheduled, DateTime.Now.AddHours(1));

        Assert.False(appointment.CanMarkNoShow);
        Assert.True(appointment.CanCancel);
        Assert.True(appointment.CanReschedule);
    }

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NoShow)]
    public void Only_a_scheduled_appointment_can_be_marked_no_show(AppointmentStatus status) =>
        Assert.False(Appointment(status, DateTime.Now.AddHours(-1)).CanMarkNoShow);

    // Edge case: a no-show has no buttons at all, even with a start time that would allow them.
    [Fact]
    public void A_no_show_cannot_be_cancelled_or_rescheduled()
    {
        var appointment = Appointment(AppointmentStatus.NoShow, DateTime.Now.AddHours(1));

        Assert.False(appointment.CanCancel);
        Assert.False(appointment.CanReschedule);
        Assert.False(appointment.CanMarkNoShow);
    }

    // Positive
    [Fact]
    public void A_scheduled_appointment_that_has_started_can_be_marked_completed()
    {
        var appointment = Appointment(AppointmentStatus.Scheduled, DateTime.Now.AddHours(-1));

        Assert.True(appointment.CanMarkCompleted);
    }

    // Edge case: the visit can be marked completed or as a no-show, never cancelled, once it has started.
    [Fact]
    public void A_started_appointment_offers_completed_and_no_show_but_not_cancel_or_reschedule()
    {
        var appointment = Appointment(AppointmentStatus.Scheduled, DateTime.Now.AddMinutes(-1));

        Assert.True(appointment.CanMarkCompleted);
        Assert.True(appointment.CanMarkNoShow);
        Assert.False(appointment.CanCancel);
        Assert.False(appointment.CanReschedule);
    }

    // Negative
    [Fact]
    public void A_scheduled_appointment_in_the_future_cannot_be_marked_completed()
    {
        var appointment = Appointment(AppointmentStatus.Scheduled, DateTime.Now.AddHours(1));

        Assert.False(appointment.CanMarkCompleted);
        Assert.True(appointment.CanCancel);
    }

    // Edge case: one minute before the start is still too early.
    [Fact]
    public void An_appointment_starting_in_one_minute_cannot_be_marked_completed() =>
        Assert.False(Appointment(AppointmentStatus.Scheduled, DateTime.Now.AddMinutes(1)).CanMarkCompleted);

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NoShow)]
    public void Only_a_scheduled_appointment_can_be_marked_completed(AppointmentStatus status) =>
        Assert.False(Appointment(status, DateTime.Now.AddHours(-1)).CanMarkCompleted);

    // Edge case: a completed appointment has no buttons at all, even with a start time that would allow them.
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void A_completed_appointment_has_no_buttons(int hoursFromNow)
    {
        var appointment = Appointment(AppointmentStatus.Completed, DateTime.Now.AddHours(hoursFromNow));

        Assert.False(appointment.CanMarkCompleted);
        Assert.False(appointment.CanMarkNoShow);
        Assert.False(appointment.CanCancel);
        Assert.False(appointment.CanReschedule);
    }

    // Positive
    [Theory]
    [InlineData(AppointmentStatus.NoShow, "No-show")]
    [InlineData(AppointmentStatus.Completed, "Completed")]
    [InlineData(AppointmentStatus.Scheduled, "Scheduled")]
    [InlineData(AppointmentStatus.Cancelled, "Cancelled")]
    public void The_status_reads_well_on_screen(AppointmentStatus status, string text) =>
        Assert.Equal(text, Appointment(status, DateTime.Now).StatusText);

    // ---- what the API sends ----

    // Positive
    [Fact]
    public void An_api_response_with_a_no_show_can_be_read()
    {
        const string json = """
            {"id":7,"doctorId":1,"doctorName":"Sarah Mitchell","patientId":2,"patientName":"Noah Garcia",
             "startsAt":"2026-12-01T09:00:00","endsAt":"2026-12-01T09:30:00","status":"NoShow","reason":null,
             "cancelledBy":null,"cancelReason":null}
            """;

        var appointment = JsonSerializer.Deserialize<AppointmentDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(AppointmentStatus.NoShow, appointment!.Status);
        Assert.Null(appointment.CancelledBy);
    }

    // Positive
    [Fact]
    public void An_api_response_with_a_completed_appointment_can_be_read()
    {
        const string json = """
            {"id":7,"doctorId":1,"doctorName":"Sarah Mitchell","patientId":2,"patientName":"Noah Garcia",
             "startsAt":"2026-12-01T09:00:00","endsAt":"2026-12-01T09:30:00","status":"Completed","reason":"Check-up",
             "cancelledBy":null,"cancelReason":null}
            """;

        var appointment = JsonSerializer.Deserialize<AppointmentDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(AppointmentStatus.Completed, appointment!.Status);
        Assert.Equal("Check-up", appointment.Reason);
        Assert.Null(appointment.CancelledBy);
    }

    // Positive
    [Fact]
    public void An_api_response_with_who_cancelled_and_why_can_be_read()
    {
        const string json = """
            {"id":7,"doctorId":1,"doctorName":"Sarah Mitchell","patientId":2,"patientName":"Noah Garcia",
             "startsAt":"2026-12-01T09:00:00","endsAt":"2026-12-01T09:30:00","status":"Cancelled","reason":null,
             "cancelledBy":"Doctor","cancelReason":"On leave"}
            """;

        var appointment = JsonSerializer.Deserialize<AppointmentDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(CancelledBy.Doctor, appointment!.CancelledBy);
        Assert.Equal("On leave", appointment.CancelReason);
    }

    // Edge case: an old cancelled appointment has no details and still reads fine.
    [Fact]
    public void A_cancelled_appointment_without_details_can_be_read()
    {
        const string json = """
            {"id":7,"doctorId":1,"doctorName":"Sarah Mitchell","patientId":2,"patientName":"Noah Garcia",
             "startsAt":"2026-12-01T09:00:00","endsAt":"2026-12-01T09:30:00","status":"Cancelled","reason":null}
            """;

        var appointment = JsonSerializer.Deserialize<AppointmentDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(AppointmentStatus.Cancelled, appointment!.Status);
        Assert.Null(appointment.CancelledBy);
        Assert.Null(appointment.CancelReason);
    }

    // ---- what the Web app sends ----

    // Positive
    [Fact]
    public async Task Cancelling_sends_who_cancelled_and_the_reason_by_name()
    {
        var api = new RecordingApi(HttpStatusCode.OK, """{"id":5,"doctorId":1,"doctorName":"A","patientId":1,"patientName":"B","startsAt":"2026-12-02T09:00:00","endsAt":"2026-12-02T09:30:00","status":"Cancelled","reason":null,"cancelledBy":"Clinic","cancelReason":"Power cut"}""");

        var result = await Client(api).CancelAsync(5, CancelledBy.Clinic, "Power cut");

        Assert.True(result.Succeeded);
        Assert.Equal("/api/appointments/5/cancel", api.Path);
        using var body = JsonDocument.Parse(api.Body!);
        Assert.Equal("Clinic", body.RootElement.GetProperty("cancelledBy").GetString());
        Assert.Equal("Power cut", body.RootElement.GetProperty("reason").GetString());
    }

    // Edge case: no reason is sent as null.
    [Fact]
    public async Task Cancelling_without_a_reason_sends_a_null_reason()
    {
        var api = new RecordingApi(HttpStatusCode.OK, """{"id":5,"doctorId":1,"doctorName":"A","patientId":1,"patientName":"B","startsAt":"2026-12-02T09:00:00","endsAt":"2026-12-02T09:30:00","status":"Cancelled","reason":null}""");

        await Client(api).CancelAsync(5, CancelledBy.Patient, null);

        using var body = JsonDocument.Parse(api.Body!);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("reason").ValueKind);
    }

    // Positive
    [Fact]
    public async Task Marking_no_show_posts_to_the_no_show_address()
    {
        var api = new RecordingApi(HttpStatusCode.OK, """{"id":5,"doctorId":1,"doctorName":"A","patientId":1,"patientName":"B","startsAt":"2026-12-01T09:00:00","endsAt":"2026-12-01T09:30:00","status":"NoShow","reason":null}""");

        var result = await Client(api).MarkNoShowAsync(5);

        Assert.True(result.Succeeded);
        Assert.Equal(HttpMethod.Post, api.Method);
        Assert.Equal("/api/appointments/5/no-show", api.Path);
        Assert.Equal(AppointmentStatus.NoShow, result.Value!.Status);
    }

    // Positive
    [Fact]
    public async Task Completing_posts_to_the_complete_address_without_a_body()
    {
        var api = new RecordingApi(HttpStatusCode.OK, """{"id":5,"doctorId":1,"doctorName":"A","patientId":1,"patientName":"B","startsAt":"2026-12-01T09:00:00","endsAt":"2026-12-01T09:30:00","status":"Completed","reason":null}""");

        var result = await Client(api).CompleteAsync(5);

        Assert.True(result.Succeeded);
        Assert.Equal(HttpMethod.Post, api.Method);
        Assert.Equal("/api/appointments/5/complete", api.Path);
        Assert.Null(api.Body);
        Assert.Equal(AppointmentStatus.Completed, result.Value!.Status);
    }

    // Negative: the message of a refusal is shown as it is.
    [Fact]
    public async Task A_refused_completion_shows_the_message_from_the_api()
    {
        const string message = "This appointment has not started yet, so it cannot be marked as completed.";
        var api = new RecordingApi(HttpStatusCode.Conflict, $$"""{"title":"Appointment could not be marked as completed","status":409,"detail":"{{message}}"}""");

        var result = await Client(api).CompleteAsync(5);

        Assert.False(result.Succeeded);
        Assert.Equal(message, result.Error);
    }

    // Negative: the appointment was deleted meanwhile (404 has no body).
    [Fact]
    public async Task Completing_an_appointment_that_no_longer_exists_says_so()
    {
        var api = new RecordingApi(HttpStatusCode.NotFound, "");

        var result = await Client(api).CompleteAsync(5);

        Assert.False(result.Succeeded);
        Assert.Equal("That record no longer exists.", result.Error);
    }

    // Negative: the service is down.
    [Fact]
    public async Task Completing_while_the_service_is_down_says_it_is_not_reachable()
    {
        var client = new AppointmentsApiClient(new HttpClient(new DownApi()) { BaseAddress = new Uri("https://localhost/") });

        var result = await client.CompleteAsync(5);

        Assert.False(result.Succeeded);
        Assert.Equal("The Appointments API is not reachable. Please try again.", result.Error);
    }

    // Edge case: a failure that is not a problem-details body still gives a readable message.
    [Fact]
    public async Task An_unreadable_error_gives_the_general_message()
    {
        var api = new RecordingApi(HttpStatusCode.InternalServerError, "<html>oops</html>");

        var result = await Client(api).CompleteAsync(5);

        Assert.Equal("Something went wrong. Please try again.", result.Error);
    }

    // Negative: the message of a refusal is shown as it is.
    [Fact]
    public async Task A_refused_no_show_shows_the_message_from_the_api()
    {
        const string message = "This appointment has not started yet, so it cannot be marked as no-show.";
        var api = new RecordingApi(HttpStatusCode.Conflict, $$"""{"title":"Appointment could not be marked as no-show","status":409,"detail":"{{message}}"}""");

        var result = await Client(api).MarkNoShowAsync(5);

        Assert.False(result.Succeeded);
        Assert.Equal(message, result.Error);
    }

    // Negative: a cancel without who cancelled is answered with a validation message that is shown as it is.
    [Fact]
    public async Task A_refused_cancel_shows_the_validation_message()
    {
        var api = new RecordingApi(HttpStatusCode.BadRequest, """{"title":"One or more validation errors occurred.","status":400,"errors":{"CancelledBy":["Please say who cancelled the appointment."]}}""");

        var result = await Client(api).CancelAsync(5, CancelledBy.Patient, null);

        Assert.Equal("Please say who cancelled the appointment.", result.Error);
    }

    // Edge case: cancelling a doctor's days sends the optional reason.
    [Fact]
    public async Task Cancelling_a_doctors_days_sends_the_reason()
    {
        var api = new RecordingApi(HttpStatusCode.OK, """{"count":2}""");

        var result = await Client(api).CancelDoctorDaysAsync(1, [new DateOnly(2026, 12, 2)], "Conference");

        Assert.Equal(2, result.Value!.Count);
        using var body = JsonDocument.Parse(api.Body!);
        Assert.Equal("Conference", body.RootElement.GetProperty("reason").GetString());
    }

    private static AppointmentsApiClient Client(RecordingApi api) =>
        new(new HttpClient(api) { BaseAddress = new Uri("https://localhost/") });

    private sealed class DownApi : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Connection refused");
    }

    private sealed class RecordingApi(HttpStatusCode status, string json) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public string? Path { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Path = request.RequestUri!.AbsolutePath;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        }
    }
}
