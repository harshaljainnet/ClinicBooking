using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using ClinicBooking.Web.Models;
using ClinicBooking.Web.Services;
using MudBlazor;
using AppointmentsPage = ClinicBooking.Web.Components.Pages.Appointments;
using BookDialog = ClinicBooking.Web.Components.Pages.BookAppointmentDialog;
using DoctorsPage = ClinicBooking.Web.Components.Pages.Doctors;
using HomePage = ClinicBooking.Web.Components.Pages.Home;
using PatientsPage = ClinicBooking.Web.Components.Pages.Patients;

namespace ClinicBooking.Appointments.Tests;

/// <summary>
/// The Web app's side of paging: the query string, the three API clients, and the pages that ask for one page at a time.
/// The pages are driven through reflection, without rendering, so that no UI test package is needed.
/// </summary>
public class WebPagingTests
{
    // ---- the query string ----

    // Positive
    [Fact]
    public void Parameters_are_joined_in_order_behind_a_question_mark() =>
        Assert.Equal("?page=2&pageSize=25&sortBy=Fee", QueryString.Build(("page", 2), ("pageSize", 25), ("sortBy", "Fee")));

    // Edge case: nothing to ask means no question mark at all.
    [Fact]
    public void Without_parameters_the_query_is_empty()
    {
        Assert.Equal("", QueryString.Build());
        Assert.Equal("", QueryString.Build(("search", null), ("gender", ""), ("specialty", "   ")));
    }

    // Edge case: empty values are left out, but false and 0 are real values.
    [Fact]
    public void Blank_values_are_left_out_but_false_and_zero_are_kept() =>
        Assert.Equal("?isActive=false&doctorId=0", QueryString.Build(("search", null), ("isActive", false), ("gender", " "), ("doctorId", 0)));

    // Positive: text is trimmed.
    [Fact]
    public void Text_is_trimmed() => Assert.Equal("?search=Asha", QueryString.Build(("search", "  Asha  ")));

    // Edge case: what would break an address is escaped, so one value can never turn into two.
    [Theory]
    [InlineData("Asha Rao", "Asha%20Rao")]
    [InlineData("a&b=c", "a%26b%3Dc")]
    [InlineData("#1+2", "%231%2B2")]
    [InlineData("100%", "100%25")]
    [InlineData("a/b?c", "a%2Fb%3Fc")]
    [InlineData("José Müller", "Jos%C3%A9%20M%C3%BCller")]
    [InlineData("asha@dummyclinicappdemo.com", "asha%40dummyclinicappdemo.com")]
    public void Values_are_escaped(string value, string escaped) =>
        Assert.Equal($"?search={escaped}", QueryString.Build(("search", value)));

    // Positive
    [Fact]
    public void Booleans_dates_and_enums_are_written_the_way_the_api_reads_them() =>
        Assert.Equal("?isActive=true&from=2026-12-03&status=NoShow",
            QueryString.Build(("isActive", true), ("from", new DateOnly(2026, 12, 3)), ("status", AppointmentStatus.NoShow)));

    // Edge case: the computer's language must not change how numbers and dates are written.
    [Fact]
    public void Numbers_and_dates_do_not_depend_on_the_language_of_the_computer()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            Assert.Equal("?fee=1.5&day=2026-12-03", QueryString.Build(("fee", 1.5), ("day", new DateOnly(2026, 12, 3))));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    // ---- the doctors client ----

    // Positive
    [Fact]
    public async Task A_page_of_doctors_is_asked_for_with_everything_in_the_query()
    {
        var api = new FakeApi(_ => Ok(PageOf([DoctorJson(1)], total: 41, page: 2, pageSize: 25)));

        await new DoctorsApiClient(Http(api)).GetPageAsync(
            2, 25, search: "Asha Rao", specialty: "ENT", isActive: true, sortBy: "Fee", descending: true);

        Assert.Equal("/api/doctors", api.Last.AbsolutePath);
        Assert.Equal("?page=2&pageSize=25&search=Asha%20Rao&specialty=ENT&isActive=true&sortBy=Fee&descending=true", api.Last.Query);
    }

    // Edge case: nothing but the page is sent when nothing else is chosen, and ascending is not written down.
    [Fact]
    public async Task A_plain_page_of_doctors_sends_only_the_page()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));

        await new DoctorsApiClient(Http(api)).GetPageAsync(1, 10);

        Assert.Equal("?page=1&pageSize=10", api.Last.Query);
    }

    // Edge case: "inactive" is a filter too.
    [Fact]
    public async Task Asking_for_inactive_doctors_sends_is_active_false()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));

        await new DoctorsApiClient(Http(api)).GetPageAsync(1, 10, isActive: false);

        Assert.Equal("?page=1&pageSize=10&isActive=false", api.Last.Query);
    }

    // Positive
    [Fact]
    public async Task A_page_of_doctors_is_read_with_its_total()
    {
        var api = new FakeApi(_ => Ok(PageOf([DoctorJson(7, "Meera", "Iyer", "Cardiology"), DoctorJson(8, "Vikram", "Singh", "ENT", active: false)], total: 41, page: 3, pageSize: 10)));

        var result = await new DoctorsApiClient(Http(api)).GetPageAsync(3, 10);

        Assert.True(result.Succeeded);
        Assert.Equal((41, 3, 10), (result.Value!.Total, result.Value.Page, result.Value.PageSize));
        Assert.Equal(["Dr. Meera Iyer", "Dr. Vikram Singh"], result.Value.Items.Select(d => d.FullName));
        Assert.Equal([true, false], result.Value.Items.Select(d => d.IsActive));
    }

    // Negative: the message of a refused request is shown as it is.
    [Fact]
    public async Task A_refused_page_request_shows_the_message_from_the_api()
    {
        var api = new FakeApi(_ => Status(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"PageSize":["The page size must be between 1 and 100."]}}"""));

        var result = await new DoctorsApiClient(Http(api)).GetPageAsync(1, 500);

        Assert.False(result.Succeeded);
        Assert.Equal("The page size must be between 1 and 100.", result.Error);
        Assert.Null(result.Value);
    }

    // Negative
    [Fact]
    public async Task A_page_of_doctors_while_the_service_is_down_says_it_is_not_reachable()
    {
        var client = new DoctorsApiClient(new HttpClient(new DownApi()) { BaseAddress = new Uri("https://localhost/") });

        var result = await client.GetPageAsync(1, 10);

        Assert.Equal("The Doctors API is not reachable. Please try again.", result.Error);
    }

    // Edge case: a load that was replaced by a newer one is cancelled. That is a failed result, never an exception.
    [Fact]
    public async Task A_cancelled_page_request_gives_a_failed_result_and_does_not_throw()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var result = await new DoctorsApiClient(Http(api)).GetPageAsync(1, 10, cancellationToken: cancelled.Token);

        Assert.False(result.Succeeded);
        Assert.Empty(api.Requests);
    }

    // Positive
    [Fact]
    public async Task The_doctor_lookup_has_every_doctor_for_the_drop_downs()
    {
        var api = new FakeApi(_ => Ok(new[]
        {
            new { id = 1, firstName = "Meera", lastName = "Iyer", specialty = "Cardiology", isActive = true },
            new { id = 2, firstName = "Vikram", lastName = "Singh", specialty = "ENT", isActive = false }
        }));

        var result = await new DoctorsApiClient(Http(api)).GetLookupAsync();

        Assert.Equal("/api/doctors/lookup", api.Last.AbsolutePath);
        Assert.Equal("", api.Last.Query);
        var doctors = result.Value!;
        Assert.Equal(["Dr. Meera Iyer", "Dr. Vikram Singh"], doctors.Select(d => d.FullName));
        Assert.Equal([true, false], doctors.Select(d => d.IsActive));
    }

    // ---- the patients client ----

    // Positive
    [Fact]
    public async Task A_page_of_patients_is_asked_for_with_everything_in_the_query()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));

        await new PatientsApiClient(Http(api)).GetPageAsync(
            3, 50, search: "diya@dummy", gender: "Female", sortBy: "DateOfBirth", descending: true);

        Assert.Equal("/api/patients", api.Last.AbsolutePath);
        Assert.Equal("?page=3&pageSize=50&search=diya%40dummy&gender=Female&sortBy=DateOfBirth&descending=true", api.Last.Query);
    }

    // Edge case
    [Fact]
    public async Task A_plain_page_of_patients_sends_only_the_page()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));

        await new PatientsApiClient(Http(api)).GetPageAsync(1, 1);

        Assert.Equal("?page=1&pageSize=1", api.Last.Query);
    }

    // Positive
    [Fact]
    public async Task A_page_of_patients_is_read_with_its_total()
    {
        var api = new FakeApi(_ => Ok(PageOf([PatientJson(4, "Diya", "Malhotra")], total: 12, page: 2, pageSize: 10)));

        var result = await new PatientsApiClient(Http(api)).GetPageAsync(2, 10);

        Assert.Equal((12, 2), (result.Value!.Total, result.Value.Page));
        var patient = Assert.Single(result.Value.Items);
        Assert.Equal(("Diya Malhotra", new DateOnly(1990, 5, 17), "Female"), (patient.FullName, patient.DateOfBirth, patient.Gender));
    }

    // Negative
    [Fact]
    public async Task A_refused_patient_page_request_shows_the_message_from_the_api()
    {
        var api = new FakeApi(_ => Status(HttpStatusCode.BadRequest,
            """{"status":400,"errors":{"Gender":["Gender must be Female, Male or Other."]}}"""));

        var result = await new PatientsApiClient(Http(api)).GetPageAsync(1, 10, gender: "Woman");

        Assert.Equal("Gender must be Female, Male or Other.", result.Error);
    }

    // ---- the appointments client ----

    // Positive
    [Fact]
    public async Task A_page_of_appointments_is_asked_for_with_everything_in_the_query()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));

        await new AppointmentsApiClient(Http(api)).GetPageAsync(
            3, 10, doctorId: 2, patientId: 5, status: AppointmentStatus.NoShow,
            from: new DateOnly(2026, 12, 1), to: new DateOnly(2026, 12, 31), sortBy: "Doctor", descending: true);

        Assert.Equal("/api/appointments", api.Last.AbsolutePath);
        Assert.Equal("?page=3&pageSize=10&doctorId=2&patientId=5&status=NoShow&from=2026-12-01&to=2026-12-31&sortBy=Doctor&descending=true", api.Last.Query);
    }

    // Edge case: only the filters that are set are sent.
    [Fact]
    public async Task A_page_of_appointments_with_one_filter_sends_only_that_filter()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));

        await new AppointmentsApiClient(Http(api)).GetPageAsync(1, 10, status: AppointmentStatus.Scheduled);

        Assert.Equal("?page=1&pageSize=10&status=Scheduled", api.Last.Query);
    }

    // Positive
    [Fact]
    public async Task A_page_of_appointments_is_read_with_its_total()
    {
        var api = new FakeApi(_ => Ok(PageOf([AppointmentJson(9)], total: 31, page: 4, pageSize: 10)));

        var result = await new AppointmentsApiClient(Http(api)).GetPageAsync(4, 10);

        Assert.Equal((31, 4, 10), (result.Value!.Total, result.Value.Page, result.Value.PageSize));
        Assert.Equal(9, Assert.Single(result.Value.Items).Id);
    }

    // Positive
    [Fact]
    public async Task The_summary_is_read_from_the_summary_address()
    {
        var api = new FakeApi(_ => Ok(new { today = 3, upcoming = 7 }));

        var result = await new AppointmentsApiClient(Http(api)).GetSummaryAsync();

        Assert.Equal("/api/appointments/summary", api.Last.AbsolutePath);
        Assert.Equal(new AppointmentSummaryDto(3, 7), result.Value);
    }

    // Negative
    [Fact]
    public async Task A_summary_that_fails_says_why()
    {
        var api = new FakeApi(_ => Status(HttpStatusCode.InternalServerError, "<html>oops</html>"));

        var result = await new AppointmentsApiClient(Http(api)).GetSummaryAsync();

        Assert.False(result.Succeeded);
        Assert.Equal("Something went wrong. Please try again.", result.Error);
    }

    // ---- all of a doctor's scheduled appointments ----

    // Positive
    [Fact]
    public async Task A_few_scheduled_appointments_come_in_one_request_with_the_right_filters()
    {
        var api = new FakeApi(_ => Ok(PageOf([AppointmentJson(1), AppointmentJson(2)], total: 2, pageSize: 100)));

        var result = await new AppointmentsApiClient(Http(api)).GetScheduledAsync(doctorId: 7);

        Assert.Single(api.Requests);
        Assert.Equal($"?page=1&pageSize=100&doctorId=7&status=Scheduled&from={DateTime.Today:yyyy-MM-dd}", api.Last.Query);
        Assert.Equal([1, 2], result.Value!.Select(a => a.Id));
    }

    // Positive: more than a page is read page by page, in order.
    [Fact]
    public async Task Many_scheduled_appointments_are_read_page_by_page()
    {
        var api = PagedAppointments(total: 250);

        var result = await new AppointmentsApiClient(Http(api)).GetScheduledAsync(7);

        Assert.Equal(3, api.Requests.Count);
        Assert.Equal(Enumerable.Range(1, 250), result.Value!.Select(a => a.Id));
    }

    // Edge case: when the last page is exactly full, the client does not ask for one more.
    [Fact]
    public async Task Reading_stops_when_the_last_page_is_exactly_full()
    {
        var api = PagedAppointments(total: 200);

        var result = await new AppointmentsApiClient(Http(api)).GetScheduledAsync(7);

        Assert.Equal(2, api.Requests.Count);
        Assert.Equal(200, result.Value!.Count);
    }

    // Edge case: a doctor with nothing scheduled.
    [Fact]
    public async Task A_doctor_with_no_scheduled_appointments_gives_an_empty_list()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0, pageSize: 100)));

        var result = await new AppointmentsApiClient(Http(api)).GetScheduledAsync(7);

        Assert.True(result.Succeeded);
        Assert.Empty(result.Value!);
        Assert.Single(api.Requests);
    }

    // Edge case: a total that is too big for what is there does not make it loop for ever.
    [Fact]
    public async Task Reading_stops_at_an_empty_page_even_when_the_total_promises_more()
    {
        var api = new FakeApi(request => Page(request) == 1
            ? Ok(PageOf(Enumerable.Range(1, 100).Select(i => AppointmentJson(i)).ToArray(), total: 500, pageSize: 100))
            : Ok(PageOf([], total: 500, page: Page(request), pageSize: 100)));

        var result = await new AppointmentsApiClient(Http(api)).GetScheduledAsync(7);

        Assert.Equal(2, api.Requests.Count);
        Assert.Equal(100, result.Value!.Count);
    }

    // Negative: a failure on a later page gives the failure, not the half that was read.
    [Fact]
    public async Task A_failure_on_the_second_page_is_reported_and_nothing_is_returned()
    {
        var api = new FakeApi(request => Page(request) == 1
            ? Ok(PageOf(Enumerable.Range(1, 100).Select(i => AppointmentJson(i)).ToArray(), total: 150, pageSize: 100))
            : Status(HttpStatusCode.ServiceUnavailable, """{"detail":"The database is busy. Please try again."}"""));

        var result = await new AppointmentsApiClient(Http(api)).GetScheduledAsync(7);

        Assert.False(result.Succeeded);
        Assert.Equal("The database is busy. Please try again.", result.Error);
        Assert.Null(result.Value);
    }

    // Negative
    [Fact]
    public async Task Reading_scheduled_appointments_while_the_service_is_down_says_so()
    {
        var client = new AppointmentsApiClient(new HttpClient(new DownApi()) { BaseAddress = new Uri("https://localhost/") });

        var result = await client.GetScheduledAsync(7);

        Assert.Equal("The Appointments API is not reachable. Please try again.", result.Error);
    }

    // ---- the home page ----

    // Positive: only counts are asked for, and each count is the total of a page of one.
    [Fact]
    public async Task The_home_page_counts_come_from_totals_and_the_summary()
    {
        var api = new FakeApi(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/doctors" => Ok(PageOf([DoctorJson(1)], total: 4, pageSize: 1)),
            "/api/patients" => Ok(PageOf([PatientJson(1)], total: 12, pageSize: 1)),
            "/api/appointments/summary" => Ok(new { today = 3, upcoming = 7 }),
            _ => Status(HttpStatusCode.NotFound)
        });
        var home = HomeWith(api);

        await Call(home, "LoadCountsAsync");

        Assert.Equal((4, 12, 3, 7), (Get<int?>(home, "_doctors"), Get<int?>(home, "_patients"), Get<int?>(home, "_today"), Get<int?>(home, "_upcoming")));
        Assert.Equal("?page=1&pageSize=1&isActive=true", api.Requests.Single(r => r.AbsolutePath == "/api/doctors").Query);
        Assert.Equal("?page=1&pageSize=1", api.Requests.Single(r => r.AbsolutePath == "/api/patients").Query);
        Assert.Equal(3, api.Requests.Count);
    }

    // Edge case: a count that cannot be known is shown as a dash (null), and the others still show.
    [Fact]
    public async Task One_service_being_down_leaves_only_its_counts_empty()
    {
        var api = new FakeApi(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/doctors" => Ok(PageOf([], total: 4, pageSize: 1)),
            "/api/patients" => Ok(PageOf([], total: 12, pageSize: 1)),
            _ => Status(HttpStatusCode.InternalServerError)
        });
        var home = HomeWith(api);

        await Call(home, "LoadCountsAsync");

        Assert.Equal((4, 12), (Get<int?>(home, "_doctors"), Get<int?>(home, "_patients")));
        Assert.Null(Get<int?>(home, "_today"));
        Assert.Null(Get<int?>(home, "_upcoming"));
    }

    // Edge case: nothing is shown as a wrong number when everything fails.
    [Fact]
    public async Task With_every_service_down_no_count_is_shown()
    {
        var home = HomeWith(new FakeApi(_ => Status(HttpStatusCode.InternalServerError)));

        await Call(home, "LoadCountsAsync");

        Assert.Equal([null, null, null, null], new[] { "_doctors", "_patients", "_today", "_upcoming" }.Select(f => Get<int?>(home, f)));
    }

    // Edge case: a clinic with nothing yet shows zeros, not dashes.
    [Fact]
    public async Task An_empty_clinic_shows_zeros()
    {
        var api = new FakeApi(request => request.RequestUri!.AbsolutePath == "/api/appointments/summary"
            ? Ok(new { today = 0, upcoming = 0 })
            : Ok(PageOf([], total: 0, pageSize: 1)));
        var home = HomeWith(api);

        await Call(home, "LoadCountsAsync");

        Assert.Equal([0, 0, 0, 0], new[] { "_doctors", "_patients", "_today", "_upcoming" }.Select(f => Get<int?>(home, f)));
    }

    // ---- the doctors page ----

    // Positive: the table counts pages from 0, the API from 1.
    [Fact]
    public async Task The_doctors_table_asks_for_the_page_after_the_one_it_counts()
    {
        var api = new FakeApi(_ => Ok(PageOf([DoctorJson(1), DoctorJson(2)], total: 41, page: 3, pageSize: 10)));
        var page = DoctorsWith(api);
        Set(page, "_search", "Asha");
        Set(page, "_specialty", "ENT");
        Set(page, "_isActive", true);

        var data = await Call<TableData<DoctorDto>>(page, "LoadPageAsync",
            new TableState { Page = 2, PageSize = 10, SortLabel = "Fee", SortDirection = SortDirection.Descending }, CancellationToken.None);

        Assert.Equal("?page=3&pageSize=10&search=Asha&specialty=ENT&isActive=true&sortBy=Fee&descending=true", api.Last.Query);
        Assert.Equal((2, 41), (data.Items!.Count(), data.TotalItems));
        Assert.Equal((true, 2, null), (Get<bool>(page, "_loadedOnce"), Get<int>(page, "_rowsShown"), Get<string?>(page, "_loadError")));
    }

    // Positive
    [Theory]
    [InlineData(SortDirection.Ascending, "?page=1&pageSize=25&sortBy=Specialty")]
    [InlineData(SortDirection.Descending, "?page=1&pageSize=25&sortBy=Specialty&descending=true")]
    [InlineData(SortDirection.None, "?page=1&pageSize=25")] // not sorted by the user: the API's own order
    public async Task The_doctors_table_sorts_as_the_column_header_says(SortDirection direction, string query)
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = DoctorsWith(api);

        await Call<TableData<DoctorDto>>(page, "LoadPageAsync",
            new TableState { Page = 0, PageSize = 25, SortLabel = "Specialty", SortDirection = direction }, CancellationToken.None);

        Assert.Equal(query, api.Last.Query);
    }

    // Negative
    [Fact]
    public async Task A_failed_doctors_load_shows_the_error_and_an_empty_table()
    {
        var page = DoctorsWith(new FakeApi(_ => Status(HttpStatusCode.ServiceUnavailable, """{"detail":"The Appointments service is unavailable."}""")));

        var data = await Call<TableData<DoctorDto>>(page, "LoadPageAsync",
            new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Empty(data.Items!);
        Assert.Equal(0, data.TotalItems);
        Assert.Equal("The Appointments service is unavailable.", Get<string?>(page, "_loadError"));
        Assert.True(Get<bool>(page, "_loadedOnce"));
    }

    // Edge case: the error goes away once a load works.
    [Fact]
    public async Task The_error_is_cleared_by_the_next_good_load()
    {
        var fail = true;
        var page = DoctorsWith(new FakeApi(_ => fail ? Status(HttpStatusCode.InternalServerError) : Ok(PageOf([DoctorJson(1)], total: 1))));
        var state = new TableState { Page = 0, PageSize = 10 };

        await Call<TableData<DoctorDto>>(page, "LoadPageAsync", state, CancellationToken.None);
        fail = false;
        await Call<TableData<DoctorDto>>(page, "LoadPageAsync", state, CancellationToken.None);

        Assert.Null(Get<string?>(page, "_loadError"));
    }

    // Edge case: a load that a newer load replaced says nothing, so it cannot show a false error.
    [Fact]
    public async Task A_replaced_doctors_load_leaves_no_error_behind()
    {
        var page = DoctorsWith(new FakeApi(_ => Ok(PageOf([DoctorJson(1)], total: 1))));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var data = await Call<TableData<DoctorDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, cancelled.Token);

        Assert.Empty(data.Items!);
        Assert.Null(Get<string?>(page, "_loadError"));
        Assert.False(Get<bool>(page, "_loadedOnce"));
    }

    // Edge case: which filters count when deciding between "no doctors yet" and "no match".
    [Theory]
    [InlineData(null, null, null, false)]
    [InlineData("", null, null, false)]
    [InlineData("   ", null, null, false)]
    [InlineData("asha", null, null, true)]
    [InlineData(null, "ENT", null, true)]
    [InlineData(null, null, true, true)]
    [InlineData(null, null, false, true)] // "inactive" is a filter, not the absence of one
    public void The_doctors_page_knows_when_a_filter_is_on(string? search, string? specialty, bool? isActive, bool expected)
    {
        var page = new DoctorsPage();
        Set(page, "_search", search);
        Set(page, "_specialty", specialty);
        Set(page, "_isActive", isActive);

        Assert.Equal(expected, Get<bool>(page, "HasFilters"));
    }

    // Positive: the specialty filter offers the specialties doctors have, by name.
    [Fact]
    public async Task The_specialty_filter_offers_only_specialties_that_doctors_have()
    {
        var api = new FakeApi(_ => Ok(new[]
        {
            new { id = 1, name = "Pediatrics", isActive = true, doctorCount = 2 },
            new { id = 2, name = "Astrology", isActive = true, doctorCount = 0 },
            new { id = 3, name = "Cardiology", isActive = false, doctorCount = 1 }
        }));
        var page = DoctorsWith(new FakeApi(_ => Ok(PageOf([], total: 0))), master: api);

        await Call(page, "LoadSpecialtiesAsync");

        Assert.Equal("/api/specialties", api.Last.AbsolutePath);
        Assert.Equal(["Cardiology", "Pediatrics"], Get<List<string>>(page, "_specialties"));
    }

    // Negative: without the list the filter is empty and the page still works.
    [Fact]
    public async Task A_specialty_list_that_fails_leaves_the_filter_empty()
    {
        var page = DoctorsWith(new FakeApi(_ => Ok(PageOf([], total: 0))), master: new FakeApi(_ => Status(HttpStatusCode.InternalServerError)));

        await Call(page, "LoadSpecialtiesAsync");

        Assert.Empty(Get<List<string>>(page, "_specialties"));
    }

    // ---- the patients page ----

    // Positive
    [Fact]
    public async Task The_patients_table_asks_for_the_page_after_the_one_it_counts()
    {
        var api = new FakeApi(_ => Ok(PageOf([PatientJson(1)], total: 12, page: 2, pageSize: 5)));
        var page = PatientsWith(api);
        Set(page, "_search", "diya@");
        Set(page, "_gender", "Female");

        var data = await Call<TableData<PatientDto>>(page, "LoadPageAsync",
            new TableState { Page = 1, PageSize = 5, SortLabel = "DateOfBirth", SortDirection = SortDirection.Ascending }, CancellationToken.None);

        Assert.Equal("?page=2&pageSize=5&search=diya%40&gender=Female&sortBy=DateOfBirth", api.Last.Query);
        Assert.Equal((1, 12), (data.Items!.Count(), data.TotalItems));
        Assert.Equal(1, Get<int>(page, "_rowsShown"));
    }

    // Negative
    [Fact]
    public async Task A_failed_patients_load_shows_the_error_and_an_empty_table()
    {
        var page = PatientsWith(new FakeApi(_ => Status(HttpStatusCode.InternalServerError)));

        var data = await Call<TableData<PatientDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Empty(data.Items!);
        Assert.Equal("Something went wrong. Please try again.", Get<string?>(page, "_loadError"));
    }

    // Edge case
    [Fact]
    public async Task A_replaced_patients_load_leaves_no_error_behind()
    {
        var page = PatientsWith(new FakeApi(_ => Ok(PageOf([], total: 0))));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Call<TableData<PatientDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, cancelled.Token);

        Assert.Null(Get<string?>(page, "_loadError"));
        Assert.False(Get<bool>(page, "_loadedOnce"));
    }

    // Edge case
    [Theory]
    [InlineData(null, null, false)]
    [InlineData("  ", null, false)]
    [InlineData("diya", null, true)]
    [InlineData(null, "Other", true)]
    public void The_patients_page_knows_when_a_filter_is_on(string? search, string? gender, bool expected)
    {
        var page = new PatientsPage();
        Set(page, "_search", search);
        Set(page, "_gender", gender);

        Assert.Equal(expected, Get<bool>(page, "HasFilters"));
    }

    // ---- the "When" filter: today / upcoming ----

    // Positive: tomorrow onwards has a start and no end.
    [Fact]
    public async Task Upcoming_asks_from_tomorrow_with_no_end()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api);
        Set(page, "_when", WhenFilter.Upcoming);

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10&status=Scheduled&from=2026-12-02", api.Last.Query);
    }

    // Positive: Today and a status work together; All status shows today's appointments of every status.
    [Fact]
    public async Task Today_with_all_statuses_asks_for_today_only()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api);
        Set(page, "_status", "All");

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10&from=2026-12-01&to=2026-12-01", api.Last.Query);
    }

    // Edge case: a date range left over from before is not sent while Today or Upcoming is chosen.
    [Fact]
    public async Task A_quick_choice_wins_over_a_stale_date_range()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api);
        Set(page, "_range", new DateRange(new DateTime(2026, 1, 1), new DateTime(2026, 1, 31)));

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10&status=Scheduled&from=2026-12-01&to=2026-12-01", api.Last.Query);
    }

    // Edge case: "today" follows the clock, also just before midnight.
    [Fact]
    public async Task Today_follows_the_clock_late_in_the_evening()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api);
        Set(page, "Time", new FixedClock(new DateTime(2026, 12, 31, 23, 59, 0)));
        Set(page, "_when", WhenFilter.Upcoming);

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10&status=Scheduled&from=2027-01-01", api.Last.Query);
    }

    // Positive: the Home page's two links open the page on that choice, with scheduled appointments.
    [Theory]
    [InlineData("today", WhenFilter.Today)]
    [InlineData("upcoming", WhenFilter.Upcoming)]
    public async Task The_address_chooses_when_and_shows_scheduled(string query, WhenFilter expected)
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api, Lookup());
        Set(page, "WhenQuery", query);

        await Call(page, "OnInitializedAsync");
        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Equal(expected, Get<WhenFilter>(page, "_when"));
        Assert.Equal("Scheduled", Get<string>(page, "_status"));
        Assert.Equal(expected == WhenFilter.Today
            ? "?page=1&pageSize=10&status=Scheduled&from=2026-12-01&to=2026-12-01"
            : "?page=1&pageSize=10&status=Scheduled&from=2026-12-02", api.Last.Query);
    }

    // Edge case: no value, or one nobody knows, keeps the default (today, scheduled).
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nonsense")]
    public async Task A_missing_or_unknown_address_value_keeps_the_default(string? query)
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))), Lookup());
        Set(page, "WhenQuery", query);

        await Call(page, "OnInitializedAsync");

        Assert.Equal(WhenFilter.Today, Get<WhenFilter>(page, "_when"));
        Assert.Equal("Scheduled", Get<string>(page, "_status"));
    }

    // Edge case: a link to all dates shows scheduled appointments of any day.
    [Fact]
    public async Task The_address_can_ask_for_all_dates()
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))), Lookup());
        Set(page, "WhenQuery", "alldates");

        await Call(page, "OnInitializedAsync");

        Assert.Equal(WhenFilter.AllDates, Get<WhenFilter>(page, "_when"));
    }

    // Positive: the query parameter is read from the address.
    [Fact]
    public void The_when_value_is_read_from_the_query_string()
    {
        var property = typeof(AppointmentsPage).GetProperty("WhenQuery")!;
        var attribute = property.GetCustomAttribute<Microsoft.AspNetCore.Components.SupplyParameterFromQueryAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("when", attribute!.Name);
    }

    // Positive: the page opens on Today.
    [Fact]
    public void The_appointments_page_opens_on_today()
    {
        Assert.Equal(WhenFilter.Today, Get<WhenFilter>(new AppointmentsPage(), "_when"));
    }

    // Positive: choosing Today or Upcoming clears the date range.
    [Theory]
    [InlineData(WhenFilter.Today)]
    [InlineData(WhenFilter.Upcoming)]
    public async Task Choosing_a_quick_filter_clears_the_date_range(WhenFilter when)
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))));
        Set(page, "_range", new DateRange(new DateTime(2026, 12, 1), new DateTime(2026, 12, 5)));
        Set(page, "_when", when);

        await Call(page, "WhenChangedAsync");

        Assert.Null(Get<DateRange?>(page, "_range"));
    }

    // Positive: choosing All dates keeps the range.
    [Fact]
    public async Task Choosing_all_dates_keeps_the_date_range()
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))));
        Set(page, "_range", new DateRange(new DateTime(2026, 12, 1), new DateTime(2026, 12, 5)));
        Set(page, "_when", WhenFilter.AllDates);

        await Call(page, "WhenChangedAsync");

        Assert.NotNull(Get<DateRange?>(page, "_range"));
    }

    // Positive: picking a date range switches the quick choice to All dates.
    [Fact]
    public async Task Picking_a_date_range_switches_to_all_dates()
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))));
        Set(page, "_range", new DateRange(new DateTime(2026, 12, 1), new DateTime(2026, 12, 5)));

        await Call(page, "RangeChangedAsync");

        Assert.Equal(WhenFilter.AllDates, Get<WhenFilter>(page, "_when"));
    }

    // Edge case: clearing the range does not change the quick choice.
    [Fact]
    public async Task Clearing_the_date_range_keeps_the_quick_choice()
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))));
        Set(page, "_when", WhenFilter.Upcoming);
        Set(page, "_range", null);

        await Call(page, "RangeChangedAsync");

        Assert.Equal(WhenFilter.Upcoming, Get<WhenFilter>(page, "_when"));
    }

    // ---- the appointments page ----

    // Positive: it opens on today's scheduled appointments, from the first page, until told otherwise.
    [Fact]
    public async Task The_appointments_table_starts_with_todays_scheduled_appointments()
    {
        var api = new FakeApi(_ => Ok(PageOf([AppointmentJson(1)], total: 1)));
        var page = AppointmentsWith(api);

        var data = await Call<TableData<AppointmentDto>>(page, "LoadPageAsync",
            new TableState { Page = 0, PageSize = 10, SortLabel = "When", SortDirection = SortDirection.Ascending }, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10&status=Scheduled&from=2026-12-01&to=2026-12-01&sortBy=When", api.Last.Query);
        Assert.Equal((1, 1), (data.Items!.Count(), data.TotalItems));
    }

    // Positive
    [Fact]
    public async Task The_appointments_table_sends_every_filter_it_has()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api);
        Set(page, "_when", WhenFilter.AllDates);
        Set(page, "_status", "NoShow");
        Set(page, "_doctorId", (int?)4);
        Set(page, "_range", new DateRange(new DateTime(2026, 12, 1, 8, 0, 0), new DateTime(2026, 12, 31)));

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync",
            new TableState { Page = 4, PageSize = 25, SortLabel = "Patient", SortDirection = SortDirection.Descending }, CancellationToken.None);

        Assert.Equal("?page=5&pageSize=25&doctorId=4&status=NoShow&from=2026-12-01&to=2026-12-31&sortBy=Patient&descending=true", api.Last.Query);
    }

    // Edge case: "All" is no status filter at all.
    [Fact]
    public async Task Choosing_all_statuses_sends_no_status()
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api);
        Set(page, "_when", WhenFilter.AllDates);
        Set(page, "_status", "All");

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10", api.Last.Query);
    }

    // Edge case: half a date range is a filter on one side.
    [Theory]
    [InlineData("2026-12-01", null, "&from=2026-12-01")]
    [InlineData(null, "2026-12-31", "&to=2026-12-31")]
    public async Task Half_a_date_range_filters_one_side(string? start, string? end, string expected)
    {
        var api = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var page = AppointmentsWith(api);
        Set(page, "_when", WhenFilter.AllDates);
        Set(page, "_status", "All");
        Set(page, "_range", new DateRange(start is null ? null : DateTime.Parse(start), end is null ? null : DateTime.Parse(end)));

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10" + expected, api.Last.Query);
    }

    // Negative
    [Fact]
    public async Task A_failed_appointments_load_shows_the_error_and_an_empty_table()
    {
        var page = AppointmentsWith(new FakeApi(_ => Status(HttpStatusCode.InternalServerError)));

        var data = await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, CancellationToken.None);

        Assert.Empty(data.Items!);
        Assert.Equal(0, data.TotalItems);
        Assert.Equal("Something went wrong. Please try again.", Get<string?>(page, "_loadError"));
    }

    // Edge case
    [Fact]
    public async Task A_replaced_appointments_load_leaves_no_error_behind()
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Call<TableData<AppointmentDto>>(page, "LoadPageAsync", new TableState { Page = 0, PageSize = 10 }, cancelled.Token);

        Assert.Null(Get<string?>(page, "_loadError"));
        Assert.False(Get<bool>(page, "_loadedOnce"));
    }

    // Edge case: a doctor or a date range counts as a filter; the status does not (it has its own empty states).
    [Theory]
    [InlineData(null, null, null, false)]
    [InlineData(4, null, null, true)]
    [InlineData(null, "2026-12-01", null, true)]
    [InlineData(null, null, "2026-12-31", true)]
    public void The_appointments_page_knows_when_other_filters_are_on(int? doctorId, string? start, string? end, bool expected)
    {
        var page = new AppointmentsPage();
        Set(page, "_doctorId", doctorId);
        Set(page, "_range", start is null && end is null ? null : new DateRange(start is null ? null : DateTime.Parse(start), end is null ? null : DateTime.Parse(end)));

        Assert.Equal(expected, Get<bool>(page, "HasOtherFilters"));
    }

    // Positive: the doctor filter offers every doctor, active or not.
    [Fact]
    public async Task The_doctor_filter_is_filled_from_the_lookup()
    {
        var doctors = new FakeApi(_ => Ok(new[]
        {
            new { id = 1, firstName = "Meera", lastName = "Iyer", specialty = "Cardiology", isActive = true },
            new { id = 2, firstName = "Vikram", lastName = "Singh", specialty = "ENT", isActive = false }
        }));
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))), doctors);

        await Call(page, "OnInitializedAsync");

        Assert.Equal(["Dr. Meera Iyer", "Dr. Vikram Singh"], Get<List<DoctorLookupDto>>(page, "_doctors").Select(d => d.FullName));
    }

    // Negative: without the doctors the page still works.
    [Fact]
    public async Task A_lookup_that_fails_leaves_the_doctor_filter_empty()
    {
        var page = AppointmentsWith(new FakeApi(_ => Ok(PageOf([], total: 0))), new FakeApi(_ => Status(HttpStatusCode.InternalServerError)));

        await Call(page, "OnInitializedAsync");

        Assert.Empty(Get<List<DoctorLookupDto>>(page, "_doctors"));
    }

    // ---- the booking dialog ----

    // Positive: active doctors only, by name, and a page of one patient is enough to know there is somebody.
    [Fact]
    public async Task The_booking_dialog_offers_active_doctors_and_checks_there_is_a_patient()
    {
        var patients = new FakeApi(_ => Ok(PageOf([PatientJson(1)], total: 5, pageSize: 1)));
        var dialog = DialogWith(Lookup(), patients);

        await Call(dialog, "OnInitializedAsync");

        Assert.Equal(["Dr. Meera Iyer", "Dr. Ravi Kumar"], Get<List<DoctorLookupDto>>(dialog, "_doctors").Select(d => d.FullName));
        Assert.True(Get<bool>(dialog, "_hasPatients"));
        Assert.Null(Get<string?>(dialog, "_error"));
        Assert.False(Get<bool>(dialog, "_loadingPeople"));
        Assert.Equal("?page=1&pageSize=1", patients.Last.Query);
    }

    // Edge case: doctors with the same last name come by first name.
    [Fact]
    public async Task Doctors_with_the_same_last_name_come_by_first_name()
    {
        var doctors = new FakeApi(_ => Ok(new[]
        {
            new { id = 1, firstName = "Zoya", lastName = "Rao", specialty = "ENT", isActive = true },
            new { id = 2, firstName = "Asha", lastName = "Rao", specialty = "ENT", isActive = true }
        }));
        var dialog = DialogWith(doctors, new FakeApi(_ => Ok(PageOf([], total: 1, pageSize: 1))));

        await Call(dialog, "OnInitializedAsync");

        Assert.Equal(["Dr. Asha Rao", "Dr. Zoya Rao"], Get<List<DoctorLookupDto>>(dialog, "_doctors").Select(d => d.FullName));
    }

    // Negative
    [Fact]
    public async Task Without_any_patient_the_booking_dialog_says_to_add_one_first()
    {
        var dialog = DialogWith(Lookup(), new FakeApi(_ => Ok(PageOf([], total: 0, pageSize: 1))));

        await Call(dialog, "OnInitializedAsync");

        Assert.Equal("Add a patient first, then come back to book an appointment.", Get<string?>(dialog, "_error"));
        Assert.Empty(Get<List<DoctorLookupDto>>(dialog, "_doctors"));
        Assert.False(Get<bool>(dialog, "_hasPatients"));
    }

    // Negative
    [Theory]
    [InlineData(0)]   // no doctors at all
    [InlineData(2)]   // doctors, but none active
    public async Task Without_an_active_doctor_the_booking_dialog_says_so(int inactive)
    {
        var doctors = new FakeApi(_ => Ok(Enumerable.Range(1, inactive)
            .Select(i => new { id = i, firstName = "Off", lastName = $"Duty{i}", specialty = "ENT", isActive = false }).ToArray()));
        var dialog = DialogWith(doctors, new FakeApi(_ => Ok(PageOf([], total: 3, pageSize: 1))));

        await Call(dialog, "OnInitializedAsync");

        Assert.Equal("There are no active doctors to book with.", Get<string?>(dialog, "_error"));
        Assert.False(Get<bool>(dialog, "_loadingPeople"));
    }

    // Negative
    [Fact]
    public async Task When_the_doctors_cannot_be_loaded_the_dialog_shows_why()
    {
        var dialog = DialogWith(new FakeApi(_ => Status(HttpStatusCode.ServiceUnavailable, """{"detail":"The Doctors service is unavailable."}""")),
            new FakeApi(_ => Ok(PageOf([], total: 3, pageSize: 1))));

        await Call(dialog, "OnInitializedAsync");

        Assert.Equal("The Doctors service is unavailable.", Get<string?>(dialog, "_error"));
        Assert.Empty(Get<List<DoctorLookupDto>>(dialog, "_doctors"));
    }

    // Negative
    [Fact]
    public async Task When_the_patients_cannot_be_loaded_the_dialog_shows_why()
    {
        var dialog = DialogWith(Lookup(), new FakeApi(_ => Status(HttpStatusCode.InternalServerError)));

        await Call(dialog, "OnInitializedAsync");

        Assert.Equal("Something went wrong. Please try again.", Get<string?>(dialog, "_error"));
        Assert.False(Get<bool>(dialog, "_hasPatients"));
    }

    // Positive: what is typed is searched on the server, 10 at a time.
    [Fact]
    public async Task Typing_in_the_patient_box_searches_the_patients_api()
    {
        var patients = new FakeApi(_ => Ok(PageOf([PatientJson(1, "Diya", "Malhotra"), PatientJson(2, "Diana", "Rao")], total: 2)));
        var dialog = DialogWith(Lookup(), patients);

        var found = await Call<IEnumerable<PatientDto>>(dialog, "SearchPatients", "Di", CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10&search=Di", patients.Last.Query);
        Assert.Equal(["Diya Malhotra", "Diana Rao"], found.Select(p => p.FullName));
    }

    // Edge case: with nothing typed the first patients are offered.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_empty_patient_box_offers_the_first_patients(string? text)
    {
        var patients = new FakeApi(_ => Ok(PageOf([PatientJson(1)], total: 1)));
        var dialog = DialogWith(Lookup(), patients);

        var found = await Call<IEnumerable<PatientDto>>(dialog, "SearchPatients", text, CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10", patients.Last.Query);
        Assert.Single(found);
    }

    // Edge case: what is typed cannot break the request.
    [Fact]
    public async Task A_name_with_special_characters_is_searched_as_it_is()
    {
        var patients = new FakeApi(_ => Ok(PageOf([], total: 0)));
        var dialog = DialogWith(Lookup(), patients);

        await Call<IEnumerable<PatientDto>>(dialog, "SearchPatients", "O'Brien & Sons #1", CancellationToken.None);

        Assert.Equal("?page=1&pageSize=10&search=O%27Brien%20%26%20Sons%20%231", patients.Last.Query);
    }

    // Negative: no match is an empty list, not an error.
    [Fact]
    public async Task A_search_with_no_match_offers_nobody_and_shows_no_error()
    {
        var dialog = DialogWith(Lookup(), new FakeApi(_ => Ok(PageOf([], total: 0))));

        var found = await Call<IEnumerable<PatientDto>>(dialog, "SearchPatients", "Nobody", CancellationToken.None);

        Assert.Empty(found);
        Assert.Null(Get<string?>(dialog, "_error"));
    }

    // Negative: a failing search offers nobody and says why.
    [Fact]
    public async Task A_failing_patient_search_offers_nobody_and_shows_the_error()
    {
        var dialog = DialogWith(Lookup(), new FakeApi(_ => Status(HttpStatusCode.ServiceUnavailable, """{"detail":"The Patients service is unavailable."}""")));

        var found = await Call<IEnumerable<PatientDto>>(dialog, "SearchPatients", "Di", CancellationToken.None);

        Assert.Empty(found);
        Assert.Equal("The Patients service is unavailable.", Get<string?>(dialog, "_error"));
    }

    // Edge case: a search that was replaced by a newer keystroke says nothing.
    [Fact]
    public async Task A_replaced_patient_search_offers_nobody_and_shows_no_error()
    {
        var dialog = DialogWith(Lookup(), new FakeApi(_ => Ok(PageOf([PatientJson(1)], total: 1))));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var found = await Call<IEnumerable<PatientDto>>(dialog, "SearchPatients", "Di", cancelled.Token);

        Assert.Empty(found);
        Assert.Null(Get<string?>(dialog, "_error"));
    }

    // Positive
    [Fact]
    public void A_doctor_reads_with_the_specialty_in_the_list()
    {
        var label = typeof(BookDialog).GetMethod("DoctorLabel", BindingFlags.NonPublic | BindingFlags.Static)!;

        Assert.Equal("Dr. Meera Iyer (Cardiology)", label.Invoke(null, [new DoctorLookupDto(2, "Meera", "Iyer", "Cardiology", true)]));
        Assert.Equal("", label.Invoke(null, [null]));
    }

    // ---- helpers ----

    private static int Page(HttpRequestMessage request) =>
        int.Parse(System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query)["page"]!);

    /// <summary>Answers like the API for 1 to <paramref name="total"/> appointments, 100 to a page.</summary>
    private static FakeApi PagedAppointments(int total) => new(request =>
    {
        var page = Page(request);
        var items = Enumerable.Range((page - 1) * 100 + 1, Math.Max(0, Math.Min(100, total - (page - 1) * 100)))
            .Select(i => AppointmentJson(i)).ToArray();
        return Ok(PageOf(items, total, page, 100));
    });

    private static FakeApi Lookup() => new(_ => Ok(new[]
    {
        new { id = 1, firstName = "Ravi", lastName = "Kumar", specialty = "ENT", isActive = true },
        new { id = 2, firstName = "Meera", lastName = "Iyer", specialty = "Cardiology", isActive = true },
        new { id = 3, firstName = "Gone", lastName = "Away", specialty = "ENT", isActive = false }
    }));

    private static HomePage HomeWith(FakeApi api)
    {
        var http = Http(api);
        var home = new HomePage();
        Set(home, "Doctors", new DoctorsApiClient(http));
        Set(home, "Patients", new PatientsApiClient(http));
        Set(home, "Appointments", new AppointmentsApiClient(http));
        return home;
    }

    private static DoctorsPage DoctorsWith(FakeApi doctors, FakeApi? master = null)
    {
        var page = new DoctorsPage();
        Set(page, "DoctorsApi", new DoctorsApiClient(Http(doctors)));
        Set(page, "MasterApi", new MasterDataApiClient(Http(master ?? doctors)));
        return page;
    }

    private static PatientsPage PatientsWith(FakeApi patients)
    {
        var page = new PatientsPage();
        Set(page, "PatientsApi", new PatientsApiClient(Http(patients)));
        return page;
    }

    private static AppointmentsPage AppointmentsWith(FakeApi appointments, FakeApi? doctors = null)
    {
        var page = new AppointmentsPage();
        Set(page, "AppointmentsApi", new AppointmentsApiClient(Http(appointments)));
        Set(page, "DoctorsApi", new DoctorsApiClient(Http(doctors ?? appointments)));
        Set(page, "Time", new FixedClock(BookingFixture.Now)); // Tuesday 1 December 2026, 10:00
        return page;
    }

    private static BookDialog DialogWith(FakeApi doctors, FakeApi patients)
    {
        var dialog = new BookDialog();
        Set(dialog, "DoctorsApi", new DoctorsApiClient(Http(doctors)));
        Set(dialog, "PatientsApi", new PatientsApiClient(Http(patients)));
        return dialog;
    }

    private static HttpClient Http(FakeApi api) => new(api) { BaseAddress = new Uri("https://localhost/") };

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static HttpResponseMessage Ok(object body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body, WebJson), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Status(HttpStatusCode code, string body = "") =>
        new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static object PageOf(object[] items, int total, int page = 1, int pageSize = 10) => new { items, total, page, pageSize };

    private static object DoctorJson(int id, string first = "Asha", string last = "Rao", string specialty = "Cardiology", bool active = true) => new
    {
        id, firstName = first, lastName = last, specialty, qualification = "MBBS", email = (string?)null, phone = (string?)null,
        yearsOfExperience = 5, consultationFee = 500m, isActive = active
    };

    private static object PatientJson(int id, string first = "Diya", string last = "Malhotra") => new
    {
        id, firstName = first, lastName = last, email = (string?)null, phone = (string?)null,
        dateOfBirth = "1990-05-17", gender = "Female", notes = (string?)null
    };

    private static object AppointmentJson(int id) => new
    {
        id, doctorId = 1, doctorName = "Meera Iyer", patientId = 1, patientName = "Noah Garcia",
        startsAt = "2026-12-02T09:00:00", endsAt = "2026-12-02T09:30:00", status = "Scheduled", reason = (string?)null,
        cancelledBy = (string?)null, cancelReason = (string?)null
    };

    // Reflection, so that the pages need not be rendered.
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static void Set(object target, string name, object? value)
    {
        switch (target.GetType().GetMember(name, Any).Single())
        {
            case FieldInfo field: field.SetValue(target, value); break;
            case PropertyInfo property: property.SetValue(target, value); break;
        }
    }

    private static T Get<T>(object target, string name) => (T)(target.GetType().GetMember(name, Any).Single() switch
    {
        FieldInfo field => field.GetValue(target),
        PropertyInfo property => property.GetValue(target),
        _ => throw new InvalidOperationException(name)
    })!;

    private static Task Call(object target, string name, params object?[] args) =>
        (Task)target.GetType().GetMethod(name, Any)!.Invoke(target, args)!;

    private static async Task<T> Call<T>(object target, string name, params object?[] args) =>
        await (Task<T>)target.GetType().GetMethod(name, Any)!.Invoke(target, args)!;

    /// <summary>Answers every request with <paramref name="respond"/> and keeps the addresses that were asked for.</summary>
    private sealed class FakeApi(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        public Uri Last => Requests[^1];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class DownApi : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Connection refused");
    }
}
