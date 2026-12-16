using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;
using ClinicBooking.Patients.Api.Controllers;
using ClinicBooking.Patients.Application;
using ClinicBooking.Patients.Domain;
using ClinicBooking.Patients.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ClinicBooking.Patients.Tests;

/// <summary>
/// Listing patients one page at a time: the page, the total, the filters, the order, and the rules for what may be asked.
/// The database is a throw-away SQLite one in memory.
/// </summary>
public sealed class PatientPagingTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly PatientsDbContext _db;
    private readonly PatientService _service;

    public PatientPagingTests()
    {
        _connection.Open();
        _db = new PatientsDbContext(new DbContextOptionsBuilder<PatientsDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _service = new PatientService(new PatientRepository(_db), new NoAppointments());
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    // ---- the page ----

    // Positive
    [Fact]
    public async Task Without_asking_for_a_page_the_first_25_come_by_name()
    {
        await AddManyAsync(30);

        var page = await _service.ListAsync(new PatientListRequest(), None);

        Assert.Equal(25, page.Items.Count);
        Assert.Equal((30, 1, 25), (page.Total, page.Page, page.PageSize));
        Assert.Equal(("Pat001", "Pat025"), (page.Items[0].LastName, page.Items[^1].LastName));
    }

    // Positive
    [Fact]
    public async Task The_second_page_has_the_rest()
    {
        await AddManyAsync(30);

        var page = await _service.ListAsync(new PatientListRequest { Page = 2 }, None);

        Assert.Equal(["Pat026", "Pat027", "Pat028", "Pat029", "Pat030"], page.Items.Select(p => p.LastName));
        Assert.Equal(30, page.Total);
    }

    // Positive
    [Fact]
    public async Task A_page_in_the_middle_has_the_right_patients()
    {
        await AddManyAsync(35);

        var page = await _service.ListAsync(new PatientListRequest { Page = 2, PageSize = 10 }, None);

        Assert.Equal(Enumerable.Range(11, 10).Select(i => $"Pat{i:D3}"), page.Items.Select(p => p.LastName));
    }

    // Positive
    [Fact]
    public async Task The_last_page_may_be_short()
    {
        await AddManyAsync(23);

        var page = await _service.ListAsync(new PatientListRequest { Page = 3, PageSize = 10 }, None);

        Assert.Equal(["Pat021", "Pat022", "Pat023"], page.Items.Select(p => p.LastName));
        Assert.Equal(23, page.Total);
    }

    // Edge case: when the patients fill the pages exactly, the page after the last is empty.
    [Fact]
    public async Task When_the_pages_are_exactly_full_the_next_one_is_empty()
    {
        await AddManyAsync(20);

        var second = await _service.ListAsync(new PatientListRequest { Page = 2, PageSize = 10 }, None);
        var third = await _service.ListAsync(new PatientListRequest { Page = 3, PageSize = 10 }, None);

        Assert.Equal(10, second.Items.Count);
        Assert.Empty(third.Items);
        Assert.Equal(20, third.Total);
    }

    // Edge case: the smallest page size, which the Home page and the Book dialog use to count.
    [Fact]
    public async Task A_page_of_one_still_tells_how_many_patients_there_are()
    {
        await AddManyAsync(7);

        var page = await _service.ListAsync(new PatientListRequest { PageSize = 1 }, None);

        Assert.Equal("Pat001", Assert.Single(page.Items).LastName);
        Assert.Equal(7, page.Total);
    }

    // Edge case: the biggest page size.
    [Fact]
    public async Task A_page_can_hold_100_patients()
    {
        await AddManyAsync(101);

        var first = await _service.ListAsync(new PatientListRequest { PageSize = 100 }, None);
        var second = await _service.ListAsync(new PatientListRequest { Page = 2, PageSize = 100 }, None);

        Assert.Equal(100, first.Items.Count);
        Assert.Equal("Pat101", Assert.Single(second.Items).LastName);
    }

    // Edge case: going through all the pages shows every patient once.
    [Fact]
    public async Task All_the_pages_together_show_every_patient_exactly_once()
    {
        await AddManyAsync(37);

        var ids = new List<int>();
        for (var page = 1; page <= 4; page++)
            ids.AddRange((await _service.ListAsync(new PatientListRequest { Page = page, PageSize = 10 }, None)).Items.Select(p => p.Id));

        Assert.Equal(37, ids.Count);
        Assert.Equal(37, ids.Distinct().Count());
    }

    // Edge case: a page past the end is not an error. It has no patients and the right total.
    [Theory]
    [InlineData(2)]
    [InlineData(99)]
    [InlineData(int.MaxValue)] // the number of rows to skip would not fit in an int
    public async Task A_page_past_the_end_is_empty_with_the_right_total(int pageNumber)
    {
        await AddManyAsync(5);

        var page = await _service.ListAsync(new PatientListRequest { Page = pageNumber, PageSize = 10 }, None);

        Assert.Empty(page.Items);
        Assert.Equal((5, pageNumber, 10), (page.Total, page.Page, page.PageSize));
    }

    // Edge case
    [Fact]
    public async Task With_no_patients_the_page_is_empty_and_the_total_is_zero()
    {
        var page = await _service.ListAsync(new PatientListRequest(), None);

        Assert.Empty(page.Items);
        Assert.Equal((0, 1), (page.Total, page.Page));
    }

    // Edge case: reading a list must not leave the patients tracked for changes.
    [Fact]
    public async Task Listing_does_not_track_the_patients()
    {
        await AddManyAsync(3);
        _db.ChangeTracker.Clear();

        await _service.ListAsync(new PatientListRequest(), None);

        Assert.Empty(_db.ChangeTracker.Entries());
    }

    // Positive
    [Fact]
    public async Task The_page_carries_the_details_of_each_patient()
    {
        var patient = await AddAsync("Diya", "Malhotra", "Female", new DateOnly(1990, 5, 17), "diya@dummyclinicappdemo.com");
        patient.Phone = "9876543210";
        patient.Notes = "Allergic to penicillin";
        await _db.SaveChangesAsync();

        var found = Assert.Single((await _service.ListAsync(new PatientListRequest(), None)).Items);

        Assert.Equal(("Diya", "Malhotra", "Female", new DateOnly(1990, 5, 17)), (found.FirstName, found.LastName, found.Gender, found.DateOfBirth));
        Assert.Equal(("diya@dummyclinicappdemo.com", "9876543210", "Allergic to penicillin"), (found.Email, found.Phone, found.Notes));
    }

    // ---- filters ----

    // Positive
    [Theory]
    [InlineData("Diya Malhotra")]                  // the full name
    [InlineData("Malhotra")]                       // part of the last name
    [InlineData("Diya")]                           // the first name
    [InlineData("iya M")]                          // across the space
    [InlineData("diya@dummy")]                     // the email
    [InlineData("  Malhotra  ")]                   // spaces around are ignored
    public async Task The_search_finds_a_patient_by_name_or_email(string search)
    {
        await AddAsync("Diya", "Malhotra", email: "diya@dummyclinicappdemo.com");
        await AddAsync("Arjun", "Singh", email: "arjun@dummyclinicappdemo.com");

        var page = await _service.ListAsync(new PatientListRequest { Search = search }, None);

        Assert.Equal("Malhotra", Assert.Single(page.Items).LastName);
        Assert.Equal(1, page.Total);
    }

    // Edge case: the email of one patient is matched even though another has none.
    [Fact]
    public async Task Searching_for_an_email_part_skips_patients_without_an_email()
    {
        await AddAsync("Diya", "Malhotra", email: null);
        await AddAsync("Arjun", "Singh", email: "arjun@dummyclinicappdemo.com");

        var page = await _service.ListAsync(new PatientListRequest { Search = "dummyclinicapp" }, None);

        Assert.Equal("Singh", Assert.Single(page.Items).LastName);
    }

    // Edge case: nothing typed means no search.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_search_shows_everyone(string? search)
    {
        await AddManyAsync(3);

        var page = await _service.ListAsync(new PatientListRequest { Search = search }, None);

        Assert.Equal(3, page.Total);
    }

    // Negative
    [Fact]
    public async Task A_search_with_no_match_gives_an_empty_page_and_a_zero_total()
    {
        await AddManyAsync(3);

        var page = await _service.ListAsync(new PatientListRequest { Search = "Nobody" }, None);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.Total);
    }

    // Edge case: characters that mean something in SQL or in a LIKE pattern are just text.
    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("'; DROP TABLE Patients; --")]
    public async Task A_search_with_special_characters_is_taken_as_text(string search)
    {
        await AddManyAsync(3);

        var page = await _service.ListAsync(new PatientListRequest { Search = search }, None);

        Assert.Empty(page.Items);
        Assert.Equal(3, await _db.Patients.CountAsync());
    }

    // Positive
    [Theory]
    [InlineData("Female", new[] { "Anita", "Chitra" })]
    [InlineData("Male", new[] { "Bharat" })]
    [InlineData("Other", new[] { "Dev" })]
    public async Task The_gender_filter_keeps_only_that_gender(string gender, string[] expected)
    {
        await AddAsync("Anita", "A", "Female");
        await AddAsync("Bharat", "B", "Male");
        await AddAsync("Chitra", "C", "Female");
        await AddAsync("Dev", "D", "Other");

        var page = await _service.ListAsync(new PatientListRequest { Gender = gender }, None);

        Assert.Equal(expected, page.Items.Select(p => p.FirstName));
        Assert.Equal(expected.Length, page.Total);
    }

    // Edge case: no gender, or an empty one, does not filter. A gender nobody has gives nothing.
    [Fact]
    public async Task A_missing_gender_does_not_filter()
    {
        await AddAsync("Anita", "A", "Female");
        await AddAsync("Bharat", "B", "Male");

        Assert.Equal(2, (await _service.ListAsync(new PatientListRequest { Gender = null }, None)).Total);
        Assert.Equal(2, (await _service.ListAsync(new PatientListRequest { Gender = "" }, None)).Total);
    }

    // Edge case: the API refuses it first, but the list itself simply finds nobody.
    [Fact]
    public async Task A_gender_nobody_has_gives_an_empty_page()
    {
        await AddAsync("Anita", "A", "Female");

        var page = await _service.ListAsync(new PatientListRequest { Gender = "Unknown" }, None);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.Total);
    }

    // Positive
    [Fact]
    public async Task Search_and_gender_work_together()
    {
        await AddAsync("Asha", "Rao", "Female");
        await AddAsync("Asha", "Nair", "Male");
        await AddAsync("Ravi", "Rao", "Male");

        var page = await _service.ListAsync(new PatientListRequest { Search = "Asha", Gender = "Male" }, None);

        Assert.Equal("Nair", Assert.Single(page.Items).LastName);
        Assert.Equal(1, page.Total);
    }

    // Edge case: the total is of the patients that match, not of the page and not of everyone.
    [Fact]
    public async Task The_total_counts_the_matching_patients_not_the_page()
    {
        for (var i = 1; i <= 12; i++) await AddAsync("F", $"Fem{i:D2}", "Female");
        for (var i = 1; i <= 8; i++) await AddAsync("M", $"Mal{i:D2}", "Male");

        var page = await _service.ListAsync(new PatientListRequest { Gender = "Female", Page = 3, PageSize = 5 }, None);

        Assert.Equal(["Fem11", "Fem12"], page.Items.Select(p => p.LastName));
        Assert.Equal(12, page.Total);
    }

    // Edge case: a page past the end of the matches, though there are more patients in all.
    [Fact]
    public async Task A_page_past_the_end_of_the_matches_is_empty()
    {
        for (var i = 1; i <= 3; i++) await AddAsync("F", $"Fem{i}", "Female");
        await AddManyAsync(30, "Male");

        var page = await _service.ListAsync(new PatientListRequest { Gender = "Female", Page = 2, PageSize = 25 }, None);

        Assert.Empty(page.Items);
        Assert.Equal(3, page.Total);
        Assert.Equal(33, await _db.Patients.CountAsync());
    }

    // ---- order ----

    // Positive
    [Theory]
    [InlineData(false, new[] { "Bose Ravi", "Kumar Asha", "Kumar Zoya", "Zed Alpha" })]
    [InlineData(true, new[] { "Zed Alpha", "Kumar Zoya", "Kumar Asha", "Bose Ravi" })]
    public async Task By_name_means_last_name_then_first_name(bool descending, string[] expected)
    {
        await AddAsync("Alpha", "Zed");
        await AddAsync("Zoya", "Kumar");
        await AddAsync("Asha", "Kumar");
        await AddAsync("Ravi", "Bose");

        var page = await _service.ListAsync(new PatientListRequest { SortBy = PatientSort.Name, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(p => $"{p.LastName} {p.FirstName}"));
    }

    // Positive: people born on the same day come by name.
    [Theory]
    [InlineData(false, new[] { "Old 1950-01-01", "Aaa 1990-06-15", "Bbb 1990-06-15", "Young 2020-12-31" })]
    [InlineData(true, new[] { "Young 2020-12-31", "Aaa 1990-06-15", "Bbb 1990-06-15", "Old 1950-01-01" })]
    public async Task By_date_of_birth_ties_come_by_name(bool descending, string[] expected)
    {
        await AddAsync("X", "Bbb", dob: new DateOnly(1990, 6, 15));
        await AddAsync("X", "Young", dob: new DateOnly(2020, 12, 31));
        await AddAsync("X", "Aaa", dob: new DateOnly(1990, 6, 15));
        await AddAsync("X", "Old", dob: new DateOnly(1950, 1, 1));

        var page = await _service.ListAsync(new PatientListRequest { SortBy = PatientSort.DateOfBirth, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(p => $"{p.LastName} {p.DateOfBirth:yyyy-MM-dd}"));
    }

    // Edge case: patients that compare equal are ordered by id, even when the order is descending.
    [Theory]
    [InlineData(PatientSort.Name, false)]
    [InlineData(PatientSort.Name, true)]
    [InlineData(PatientSort.DateOfBirth, false)]
    [InlineData(PatientSort.DateOfBirth, true)]
    public async Task Patients_that_compare_equal_never_swap_places_between_pages(PatientSort sort, bool descending)
    {
        for (var i = 0; i < 15; i++) await AddAsync("Same", "Same");

        var ids = new List<int>();
        for (var page = 1; page <= 3; page++)
            ids.AddRange((await _service.ListAsync(new PatientListRequest { SortBy = sort, Descending = descending, Page = page, PageSize = 5 }, None)).Items.Select(p => p.Id));

        Assert.Equal(ids.Order().ToList(), ids);
        Assert.Equal(15, ids.Distinct().Count());
    }

    // Edge case: the pages of a sorted list put together are the whole list in that order.
    [Fact]
    public async Task Pages_of_a_sorted_list_put_together_are_the_whole_sorted_list()
    {
        var days = new[] { 20, 5, 28, 5, 11, 1, 5, 17 };
        for (var i = 0; i < days.Length; i++) await AddAsync("A", $"Pat{i}", dob: new DateOnly(1990, 3, days[i]));

        var all = new List<int>();
        for (var page = 1; page <= 3; page++)
            all.AddRange((await _service.ListAsync(new PatientListRequest { SortBy = PatientSort.DateOfBirth, Descending = true, Page = page, PageSize = 3 }, None)).Items.Select(p => p.DateOfBirth.Day));

        Assert.Equal(days.OrderByDescending(d => d), all);
    }

    // Edge case: the order is applied to the filtered patients, before the page is cut.
    [Fact]
    public async Task Order_and_filter_apply_before_the_page_is_cut()
    {
        await AddAsync("A", "Oldest", "Female", new DateOnly(1950, 1, 1));
        await AddAsync("B", "Youngest", "Female", new DateOnly(2020, 1, 1));
        await AddAsync("C", "Youngester", "Male", new DateOnly(2024, 1, 1));
        await AddAsync("D", "Middle", "Female", new DateOnly(1990, 1, 1));

        var page = await _service.ListAsync(new PatientListRequest { Gender = "Female", SortBy = PatientSort.DateOfBirth, Descending = true, PageSize = 2 }, None);

        Assert.Equal(["Youngest", "Middle"], page.Items.Select(p => p.LastName));
        Assert.Equal(3, page.Total);
    }

    // Edge case: SQLite hands back rows that tie in the order they were added, so the tests above cannot tell whether the
    // query itself breaks ties. SQL Server may return tied rows in any order, so the Id must be the last term of ORDER BY.
    [Theory]
    [InlineData(PatientSort.Name, false)]
    [InlineData(PatientSort.Name, true)]
    [InlineData(PatientSort.DateOfBirth, false)]
    [InlineData(PatientSort.DateOfBirth, true)]
    public async Task The_page_query_ends_its_order_by_with_the_id(PatientSort sort, bool descending)
    {
        await AddManyAsync(6); // with no rows the page query is not even run
        var sql = new List<string>();
        await using var logged = new PatientsDbContext(new DbContextOptionsBuilder<PatientsDbContext>()
            .UseSqlite(_connection)
            .LogTo(sql.Add, [RelationalEventId.CommandExecuted]).Options);

        await new PatientRepository(logged).ListAsync(new PatientListRequest { SortBy = sort, Descending = descending, PageSize = 5 }, None);

        var orderBy = Regex.Match(Assert.Single(sql, text => text.Contains("ORDER BY")), @"ORDER BY (.*?)\s+LIMIT", RegexOptions.Singleline);
        Assert.True(orderBy.Success);
        Assert.Matches(@"\.""Id""$", orderBy.Groups[1].Value.Trim());
    }

    // ---- what may be asked ----

    // Positive
    [Fact]
    public void By_default_the_first_page_of_25_by_name_is_asked_for()
    {
        var request = new PatientListRequest();

        Assert.Equal((1, 25, PatientSort.Name, false), (request.Page, request.PageSize, request.SortBy, request.Descending));
        Assert.Null(request.Search);
        Assert.Null(request.Gender);
        Assert.Empty(Problems(request));
    }

    // Positive: the edges of what is accepted.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 100)]
    [InlineData(7, 25)]
    public void These_pages_are_accepted(int page, int pageSize) =>
        Assert.Empty(Problems(new PatientListRequest { Page = page, PageSize = pageSize }));

    // Negative
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void A_page_number_below_1_is_refused(int page) =>
        Assert.Equal("The page number must be 1 or more.", Assert.Single(Problems(new PatientListRequest { Page = page })));

    // Negative
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(101)]
    [InlineData(100000)]
    public void A_page_size_outside_1_to_100_is_refused(int pageSize) =>
        Assert.Equal("The page size must be between 1 and 100.", Assert.Single(Problems(new PatientListRequest { PageSize = pageSize })));

    // Negative
    [Fact]
    public void An_order_that_does_not_exist_is_refused() =>
        Assert.Equal("Sort by Name or DateOfBirth.", Assert.Single(Problems(new PatientListRequest { SortBy = (PatientSort)99 })));

    // Positive
    [Theory]
    [InlineData("Female")]
    [InlineData("Male")]
    [InlineData("Other")]
    [InlineData(null)]
    public void These_genders_are_accepted(string? gender) =>
        Assert.Empty(Problems(new PatientListRequest { Gender = gender }));

    // Negative: the names are written as the Web app sends them.
    [Theory]
    [InlineData("Unknown")]
    [InlineData("female")]
    [InlineData("Woman")]
    public void A_gender_that_is_not_one_of_the_three_is_refused(string gender) =>
        Assert.Equal("Gender must be Female, Male or Other.", Assert.Single(Problems(new PatientListRequest { Gender = gender })));

    // Negative: every mistake is reported, not only the first.
    [Fact]
    public void Several_mistakes_are_all_reported() =>
        Assert.Equal(4, Problems(new PatientListRequest { Page = 0, PageSize = 500, SortBy = (PatientSort)42, Gender = "x" }).Count);

    // Edge case: how many rows come before a page.
    [Theory]
    [InlineData(1, 25, 0L)]
    [InlineData(2, 25, 25L)]
    [InlineData(3, 10, 20L)]
    [InlineData(0, 10, 0L)]   // never negative, even when the page was not checked
    [InlineData(-5, 10, 0L)]
    [InlineData(int.MaxValue, 100, 214748364600L)]
    public void The_rows_before_a_page_never_overflow(int page, int pageSize, long expected) =>
        Assert.Equal(expected, new PatientListRequest { Page = page, PageSize = pageSize }.RowsBefore);

    // ---- the controller ----

    // Positive
    [Fact]
    public async Task The_controller_returns_the_page_from_the_service()
    {
        await AddManyAsync(12);

        var result = await new PatientsController(_service).GetAll(new PatientListRequest { Page = 2, PageSize = 5 }, None);

        Assert.Equal(["Pat006", "Pat007", "Pat008", "Pat009", "Pat010"], result.Value!.Items.Select(p => p.LastName));
        Assert.Equal(12, result.Value.Total);
    }

    // Edge case: without [FromQuery] an API controller would look for the request in the body of a GET.
    [Fact]
    public void The_list_request_is_read_from_the_query_string()
    {
        var parameter = typeof(PatientsController).GetMethod(nameof(PatientsController.GetAll))!.GetParameters().First();

        Assert.IsType<FromQueryAttribute>(Assert.Single(parameter.GetCustomAttributes(typeof(FromQueryAttribute), inherit: false)));
        Assert.Equal(typeof(PatientListRequest), parameter.ParameterType);
        Assert.Null(typeof(PatientsController).GetMethod(nameof(PatientsController.GetAll))!.GetCustomAttribute<HttpGetAttribute>()!.Template);
    }

    // ---- helpers ----

    private static List<string> Problems(PatientListRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage!).ToList();
    }

    private async Task<Patient> AddAsync(
        string first, string last, string gender = "Female", DateOnly? dob = null, string? email = null)
    {
        var patient = new Patient
        {
            FirstName = first, LastName = last, Gender = gender, DateOfBirth = dob ?? new DateOnly(1990, 1, 1), Email = email
        };
        _db.Patients.Add(patient);
        await _db.SaveChangesAsync();
        return patient;
    }

    /// <summary>Patients with the last names Pat001, Pat002 and so on, so that the order by name is the order added.</summary>
    private async Task AddManyAsync(int count, string gender = "Female")
    {
        _db.Patients.AddRange(Enumerable.Range(1, count).Select(i => new Patient
        {
            FirstName = "A", LastName = $"Pat{i:D3}", Gender = gender, DateOfBirth = new DateOnly(1990, 1, 1)
        }));
        await _db.SaveChangesAsync();
    }

    private sealed class NoAppointments : IAppointmentsClient
    {
        public Task<int?> CountUpcomingForPatientAsync(int patientId, CancellationToken ct) => Task.FromResult<int?>(0);
    }
}
