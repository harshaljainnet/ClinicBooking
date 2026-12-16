using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;
using ClinicBooking.Doctors.Api.Controllers;
using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Domain;
using ClinicBooking.Doctors.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ClinicBooking.Doctors.Tests;

/// <summary>
/// Listing doctors one page at a time: the page, the total, the filters, the order, and the rules for what may be asked.
/// The database is a throw-away SQLite one in memory.
/// </summary>
public sealed class DoctorPagingTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DoctorsDbContext _db;
    private readonly DoctorService _service;

    public DoctorPagingTests()
    {
        _connection.Open();
        _db = new DoctorsDbContext(new DbContextOptionsBuilder<DoctorsDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _service = new DoctorService(new DoctorRepository(_db), new MasterDataRepository(_db), new NoAppointments(), TimeProvider.System);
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

        var page = await _service.ListAsync(new DoctorListRequest(), None);

        Assert.Equal(25, page.Items.Count);
        Assert.Equal((30, 1, 25), (page.Total, page.Page, page.PageSize));
        Assert.Equal(("Doc001", "Doc025"), (page.Items[0].LastName, page.Items[^1].LastName));
    }

    // Positive
    [Fact]
    public async Task The_second_page_has_the_rest()
    {
        await AddManyAsync(30);

        var page = await _service.ListAsync(Request(page: 2, pageSize: 25), None);

        Assert.Equal(["Doc026", "Doc027", "Doc028", "Doc029", "Doc030"], page.Items.Select(d => d.LastName));
        Assert.Equal(30, page.Total);
    }

    // Positive
    [Fact]
    public async Task A_page_in_the_middle_has_the_right_doctors()
    {
        await AddManyAsync(35);

        var page = await _service.ListAsync(Request(page: 2, pageSize: 10), None);

        Assert.Equal(Enumerable.Range(11, 10).Select(i => $"Doc{i:D3}"), page.Items.Select(d => d.LastName));
    }

    // Positive
    [Fact]
    public async Task The_last_page_may_be_short()
    {
        await AddManyAsync(23);

        var page = await _service.ListAsync(Request(page: 3, pageSize: 10), None);

        Assert.Equal(["Doc021", "Doc022", "Doc023"], page.Items.Select(d => d.LastName));
        Assert.Equal(23, page.Total);
    }

    // Edge case: when the doctors fill the pages exactly, the page after the last is empty.
    [Fact]
    public async Task When_the_pages_are_exactly_full_the_next_one_is_empty()
    {
        await AddManyAsync(20);

        var second = await _service.ListAsync(Request(page: 2, pageSize: 10), None);
        var third = await _service.ListAsync(Request(page: 3, pageSize: 10), None);

        Assert.Equal(10, second.Items.Count);
        Assert.Empty(third.Items);
        Assert.Equal(20, third.Total);
    }

    // Edge case: the smallest page size.
    [Fact]
    public async Task A_page_can_hold_a_single_doctor()
    {
        await AddManyAsync(5);

        var page = await _service.ListAsync(Request(page: 3, pageSize: 1), None);

        Assert.Equal("Doc003", Assert.Single(page.Items).LastName);
    }

    // Edge case: the biggest page size.
    [Fact]
    public async Task A_page_can_hold_100_doctors()
    {
        await AddManyAsync(101);

        var first = await _service.ListAsync(Request(page: 1, pageSize: 100), None);
        var second = await _service.ListAsync(Request(page: 2, pageSize: 100), None);

        Assert.Equal(100, first.Items.Count);
        Assert.Equal("Doc101", Assert.Single(second.Items).LastName);
    }

    // Edge case: going through all the pages shows every doctor once.
    [Fact]
    public async Task All_the_pages_together_show_every_doctor_exactly_once()
    {
        await AddManyAsync(37);

        var ids = new List<int>();
        for (var page = 1; page <= 4; page++)
            ids.AddRange((await _service.ListAsync(Request(page, pageSize: 10), None)).Items.Select(d => d.Id));

        Assert.Equal(37, ids.Count);
        Assert.Equal(37, ids.Distinct().Count());
    }

    // Edge case: a page past the end is not an error. It has no doctors and the right total.
    [Theory]
    [InlineData(2)]
    [InlineData(99)]
    [InlineData(int.MaxValue)] // the number of rows to skip would not fit in an int
    public async Task A_page_past_the_end_is_empty_with_the_right_total(int pageNumber)
    {
        await AddManyAsync(5);

        var page = await _service.ListAsync(Request(pageNumber, pageSize: 10), None);

        Assert.Empty(page.Items);
        Assert.Equal((5, pageNumber, 10), (page.Total, page.Page, page.PageSize));
    }

    // Edge case
    [Fact]
    public async Task With_no_doctors_the_page_is_empty_and_the_total_is_zero()
    {
        var page = await _service.ListAsync(new DoctorListRequest(), None);

        Assert.Empty(page.Items);
        Assert.Equal((0, 1), (page.Total, page.Page));
    }

    // Edge case: reading a list must not leave the doctors tracked for changes.
    [Fact]
    public async Task Listing_does_not_track_the_doctors()
    {
        await AddManyAsync(3);
        _db.ChangeTracker.Clear();

        await _service.ListAsync(new DoctorListRequest(), None);

        Assert.Empty(_db.ChangeTracker.Entries());
    }

    // Positive
    [Fact]
    public async Task The_page_carries_the_details_of_each_doctor()
    {
        await AddAsync("Asha", "Rao", "Cardiology", years: 12, fee: 750.50m, email: "asha@dummyclinicappdemo.com");

        var doctor = Assert.Single((await _service.ListAsync(new DoctorListRequest(), None)).Items);

        Assert.Equal(("Asha", "Rao", "Cardiology", "MBBS"), (doctor.FirstName, doctor.LastName, doctor.Specialty, doctor.Qualification));
        Assert.Equal(("asha@dummyclinicappdemo.com", 12, 750.50m, true), (doctor.Email, doctor.YearsOfExperience, doctor.ConsultationFee, doctor.IsActive));
    }

    // ---- filters ----

    // Positive
    [Theory]
    [InlineData("Asha Rao")]                       // the full name
    [InlineData("Rao")]                            // part of the last name
    [InlineData("Asha")]                           // the first name
    [InlineData("sha R")]                          // across the space
    [InlineData("asha@dummy")]                     // the email
    [InlineData("  Rao  ")]                        // spaces around are ignored
    public async Task The_search_finds_a_doctor_by_name_or_email(string search)
    {
        await AddAsync("Asha", "Rao", email: "asha@dummyclinicappdemo.com");
        await AddAsync("Vikram", "Singh", email: "vikram@dummyclinicappdemo.com");

        var page = await _service.ListAsync(new DoctorListRequest { Search = search }, None);

        Assert.Equal("Rao", Assert.Single(page.Items).LastName);
        Assert.Equal(1, page.Total);
    }

    // Edge case: the email of one doctor is matched even though another has none.
    [Fact]
    public async Task Searching_for_an_email_part_skips_doctors_without_an_email()
    {
        await AddAsync("Asha", "Rao", email: null);
        await AddAsync("Vikram", "Singh", email: "vikram@dummyclinicappdemo.com");

        var page = await _service.ListAsync(new DoctorListRequest { Search = "dummyclinicapp" }, None);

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

        var page = await _service.ListAsync(new DoctorListRequest { Search = search }, None);

        Assert.Equal(3, page.Total);
    }

    // Negative
    [Fact]
    public async Task A_search_with_no_match_gives_an_empty_page_and_a_zero_total()
    {
        await AddManyAsync(3);

        var page = await _service.ListAsync(new DoctorListRequest { Search = "Nobody" }, None);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.Total);
    }

    // Edge case: characters that mean something in SQL or in a LIKE pattern are just text.
    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("'; DROP TABLE Doctors; --")]
    public async Task A_search_with_special_characters_is_taken_as_text(string search)
    {
        await AddManyAsync(3);

        var page = await _service.ListAsync(new DoctorListRequest { Search = search }, None);

        Assert.Empty(page.Items);
        Assert.Equal(3, await _db.Doctors.CountAsync());
    }

    // Positive
    [Fact]
    public async Task The_specialty_filter_keeps_only_that_specialty()
    {
        await AddAsync("A", "One", "Cardiology");
        await AddAsync("B", "Two", "ENT");
        await AddAsync("C", "Three", "Cardiology");

        var page = await _service.ListAsync(new DoctorListRequest { Specialty = "Cardiology" }, None);

        Assert.Equal(["One", "Three"], page.Items.Select(d => d.LastName));
        Assert.Equal(2, page.Total);
    }

    // Edge case: a specialty nobody has, and an empty one.
    [Fact]
    public async Task An_unknown_specialty_gives_nothing_and_an_empty_one_does_not_filter()
    {
        await AddManyAsync(3);

        Assert.Equal(0, (await _service.ListAsync(new DoctorListRequest { Specialty = "Astrology" }, None)).Total);
        Assert.Equal(3, (await _service.ListAsync(new DoctorListRequest { Specialty = "" }, None)).Total);
    }

    // Positive
    [Theory]
    [InlineData(true, new[] { "One", "Three" })]
    [InlineData(false, new[] { "Two" })]
    [InlineData(null, new[] { "One", "Three", "Two" })]
    public async Task The_status_filter_keeps_active_or_inactive_doctors(bool? isActive, string[] expected)
    {
        await AddAsync("A", "One");
        await AddAsync("B", "Two", active: false);
        await AddAsync("C", "Three");

        var page = await _service.ListAsync(new DoctorListRequest { IsActive = isActive, SortBy = DoctorSort.Name }, None);

        Assert.Equal(expected.Order(), page.Items.Select(d => d.LastName).Order());
        Assert.Equal(expected.Length, page.Total);
    }

    // Positive
    [Fact]
    public async Task Filters_work_together()
    {
        await AddAsync("Asha", "Rao", "Cardiology");
        await AddAsync("Asha", "Iyer", "ENT");
        await AddAsync("Asha", "Nair", "Cardiology", active: false);
        await AddAsync("Vikram", "Singh", "Cardiology");

        var page = await _service.ListAsync(new DoctorListRequest { Search = "Asha", Specialty = "Cardiology", IsActive = true }, None);

        Assert.Equal("Rao", Assert.Single(page.Items).LastName);
        Assert.Equal(1, page.Total);
    }

    // Edge case: the total is of the doctors that match, not of the page and not of everyone.
    [Fact]
    public async Task The_total_counts_the_matching_doctors_not_the_page()
    {
        for (var i = 1; i <= 12; i++) await AddAsync("A", $"Heart{i:D2}", "Cardiology");
        for (var i = 1; i <= 8; i++) await AddAsync("B", $"Ear{i:D2}", "ENT");

        var page = await _service.ListAsync(new DoctorListRequest { Specialty = "Cardiology", Page = 3, PageSize = 5 }, None);

        Assert.Equal(["Heart11", "Heart12"], page.Items.Select(d => d.LastName));
        Assert.Equal(12, page.Total);
    }

    // Edge case: a page past the end of the filtered doctors, though there are more doctors in all.
    [Fact]
    public async Task A_page_past_the_end_of_the_matches_is_empty()
    {
        for (var i = 1; i <= 3; i++) await AddAsync("A", $"Heart{i}", "Cardiology");
        await AddManyAsync(30, "ENT");

        var page = await _service.ListAsync(new DoctorListRequest { Specialty = "Cardiology", Page = 2, PageSize = 25 }, None);

        Assert.Empty(page.Items);
        Assert.Equal(3, page.Total);
        Assert.Equal(33, await _db.Doctors.CountAsync());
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

        var page = await _service.ListAsync(new DoctorListRequest { SortBy = DoctorSort.Name, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(d => $"{d.LastName} {d.FirstName}"));
    }

    // Positive: doctors with the same specialty come by name.
    [Theory]
    [InlineData(false, new[] { "Cardiology Bose", "Cardiology Mehta", "Dermatology Rao", "ENT Iyer" })]
    [InlineData(true, new[] { "ENT Iyer", "Dermatology Rao", "Cardiology Bose", "Cardiology Mehta" })]
    public async Task By_specialty_ties_come_by_name(bool descending, string[] expected)
    {
        await AddAsync("A", "Mehta", "Cardiology");
        await AddAsync("B", "Iyer", "ENT");
        await AddAsync("C", "Rao", "Dermatology");
        await AddAsync("D", "Bose", "Cardiology");

        var page = await _service.ListAsync(new DoctorListRequest { SortBy = DoctorSort.Specialty, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(d => $"{d.Specialty} {d.LastName}"));
    }

    // Positive
    [Theory]
    [InlineData(false, new[] { "Bose 0", "Mehta 5", "Rao 5", "Iyer 30" })]
    [InlineData(true, new[] { "Iyer 30", "Mehta 5", "Rao 5", "Bose 0" })]
    public async Task By_experience_ties_come_by_name(bool descending, string[] expected)
    {
        await AddAsync("A", "Rao", years: 5);
        await AddAsync("B", "Iyer", years: 30);
        await AddAsync("C", "Mehta", years: 5);
        await AddAsync("D", "Bose", years: 0);

        var page = await _service.ListAsync(new DoctorListRequest { SortBy = DoctorSort.Experience, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(d => $"{d.LastName} {d.YearsOfExperience}"));
    }

    // Positive: fees are compared as numbers, so 99.99 comes before 100 and 1000 comes after 500.5.
    [Theory]
    [InlineData(false, new[] { 0, 99.99, 100, 500.5, 1000, 100000 })]
    [InlineData(true, new[] { 100000, 1000, 500.5, 100, 99.99, 0 })]
    public async Task By_fee_compares_the_amounts_as_numbers(bool descending, double[] expected)
    {
        foreach (var fee in new[] { 500.5m, 100000m, 99.99m, 1000m, 0m, 100m })
            await AddAsync("A", $"Fee{fee}", fee: fee);

        var page = await _service.ListAsync(new DoctorListRequest { SortBy = DoctorSort.Fee, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(d => (double)d.ConsultationFee));
    }

    // Edge case: doctors that compare equal are ordered by id, even when the order is descending.
    [Theory]
    [InlineData(DoctorSort.Name, false)]
    [InlineData(DoctorSort.Name, true)]
    [InlineData(DoctorSort.Specialty, false)]
    [InlineData(DoctorSort.Specialty, true)]
    [InlineData(DoctorSort.Experience, true)]
    [InlineData(DoctorSort.Fee, true)]
    public async Task Doctors_that_compare_equal_never_swap_places_between_pages(DoctorSort sort, bool descending)
    {
        for (var i = 0; i < 15; i++) await AddAsync("Same", "Same");

        var ids = new List<int>();
        for (var page = 1; page <= 3; page++)
            ids.AddRange((await _service.ListAsync(new DoctorListRequest { SortBy = sort, Descending = descending, Page = page, PageSize = 5 }, None)).Items.Select(d => d.Id));

        Assert.Equal(ids.Order().ToList(), ids);
        Assert.Equal(15, ids.Distinct().Count());
    }

    // Edge case: the pages of a sorted list put together are the whole list in that order.
    [Fact]
    public async Task Pages_of_a_sorted_list_put_together_are_the_whole_sorted_list()
    {
        var fees = new[] { 300m, 100m, 500m, 100m, 900m, 700m, 100m, 200m };
        for (var i = 0; i < fees.Length; i++) await AddAsync("A", $"Doc{i}", fee: fees[i]);

        var all = new List<decimal>();
        for (var page = 1; page <= 3; page++)
            all.AddRange((await _service.ListAsync(new DoctorListRequest { SortBy = DoctorSort.Fee, Descending = true, Page = page, PageSize = 3 }, None)).Items.Select(d => d.ConsultationFee));

        Assert.Equal(fees.OrderByDescending(f => f), all);
    }

    // Edge case: the order is applied to the filtered doctors, before the page is cut.
    [Fact]
    public async Task Order_and_filter_apply_before_the_page_is_cut()
    {
        await AddAsync("A", "Cheap", "Cardiology", fee: 100);
        await AddAsync("B", "Dear", "Cardiology", fee: 900);
        await AddAsync("C", "Dearest", "ENT", fee: 5000);
        await AddAsync("D", "Middle", "Cardiology", fee: 500);

        var page = await _service.ListAsync(new DoctorListRequest { Specialty = "Cardiology", SortBy = DoctorSort.Fee, Descending = true, PageSize = 2 }, None);

        Assert.Equal(["Dear", "Middle"], page.Items.Select(d => d.LastName));
        Assert.Equal(3, page.Total);
    }

    // ---- the drop-down list ----

    // Positive
    [Fact]
    public async Task The_lookup_has_every_doctor_active_or_not_by_name()
    {
        await AddAsync("Zoya", "Kumar", "ENT", active: false);
        await AddAsync("Asha", "Kumar", "Cardiology");
        await AddAsync("Ravi", "Bose", "Dermatology");

        var lookup = await _service.LookupAsync(None);

        Assert.Equal(["Bose Ravi", "Kumar Asha", "Kumar Zoya"], lookup.Select(d => $"{d.LastName} {d.FirstName}"));
        Assert.Equal([true, true, false], lookup.Select(d => d.IsActive));
        Assert.Equal("Dermatology", lookup[0].Specialty);
    }

    // Edge case: it is not paged, however many doctors there are.
    [Fact]
    public async Task The_lookup_is_not_cut_at_a_page()
    {
        await AddManyAsync(130);

        Assert.Equal(130, (await _service.LookupAsync(None)).Count);
    }

    // Edge case
    [Fact]
    public async Task The_lookup_is_empty_without_doctors() => Assert.Empty(await _service.LookupAsync(None));

    // Edge case: SQLite hands back rows that tie in the order they were added, so the tests above cannot tell whether the
    // query itself breaks ties. SQL Server may return tied rows in any order, so the Id must be the last term of ORDER BY.
    [Theory]
    [InlineData(DoctorSort.Name, false)]
    [InlineData(DoctorSort.Name, true)]
    [InlineData(DoctorSort.Specialty, false)]
    [InlineData(DoctorSort.Specialty, true)]
    [InlineData(DoctorSort.Experience, false)]
    [InlineData(DoctorSort.Experience, true)]
    [InlineData(DoctorSort.Fee, false)]
    [InlineData(DoctorSort.Fee, true)]
    public async Task The_page_query_ends_its_order_by_with_the_id(DoctorSort sort, bool descending)
    {
        await AddManyAsync(6); // with no rows the page query is not even run
        var sql = new List<string>();
        await using var logged = new DoctorsDbContext(new DbContextOptionsBuilder<DoctorsDbContext>()
            .UseSqlite(_connection)
            .LogTo(sql.Add, [RelationalEventId.CommandExecuted]).Options);

        await new DoctorRepository(logged).ListAsync(new DoctorListRequest { SortBy = sort, Descending = descending, PageSize = 5 }, None);

        var orderBy = Regex.Match(Assert.Single(sql, text => text.Contains("ORDER BY")), @"ORDER BY (.*?)\s+LIMIT", RegexOptions.Singleline);
        Assert.True(orderBy.Success);
        Assert.Matches(@"\.""Id""$", orderBy.Groups[1].Value.Trim());
    }

    // ---- what may be asked ----

    // Positive
    [Fact]
    public void By_default_the_first_page_of_25_by_name_is_asked_for()
    {
        var request = new DoctorListRequest();

        Assert.Equal((1, 25, DoctorSort.Name, false), (request.Page, request.PageSize, request.SortBy, request.Descending));
        Assert.Null(request.Search);
        Assert.Null(request.Specialty);
        Assert.Null(request.IsActive);
        Assert.Empty(Problems(request));
    }

    // Positive: the edges of what is accepted.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 100)]
    [InlineData(7, 25)]
    public void These_pages_are_accepted(int page, int pageSize) =>
        Assert.Empty(Problems(new DoctorListRequest { Page = page, PageSize = pageSize }));

    // Negative
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void A_page_number_below_1_is_refused(int page) =>
        Assert.Equal("The page number must be 1 or more.", Assert.Single(Problems(new DoctorListRequest { Page = page })));

    // Negative
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(101)]
    [InlineData(100000)]
    public void A_page_size_outside_1_to_100_is_refused(int pageSize) =>
        Assert.Equal("The page size must be between 1 and 100.", Assert.Single(Problems(new DoctorListRequest { PageSize = pageSize })));

    // Negative
    [Fact]
    public void An_order_that_does_not_exist_is_refused() =>
        Assert.Equal("Sort by Name, Specialty, Experience or Fee.", Assert.Single(Problems(new DoctorListRequest { SortBy = (DoctorSort)99 })));

    // Negative: every mistake is reported, not only the first.
    [Fact]
    public void Several_mistakes_are_all_reported() =>
        Assert.Equal(3, Problems(new DoctorListRequest { Page = 0, PageSize = 500, SortBy = (DoctorSort)42 }).Count);

    // Edge case: how many rows come before a page.
    [Theory]
    [InlineData(1, 25, 0L)]
    [InlineData(2, 25, 25L)]
    [InlineData(3, 10, 20L)]
    [InlineData(1, 100, 0L)]
    [InlineData(0, 10, 0L)]   // never negative, even when the page was not checked
    [InlineData(-5, 10, 0L)]
    [InlineData(int.MaxValue, 100, 214748364600L)]
    public void The_rows_before_a_page_never_overflow(int page, int pageSize, long expected) =>
        Assert.Equal(expected, new DoctorListRequest { Page = page, PageSize = pageSize }.RowsBefore);

    // ---- the controller ----

    // Positive
    [Fact]
    public async Task The_controller_returns_the_page_from_the_service()
    {
        await AddManyAsync(12);

        var result = await new DoctorsController(_service).GetAll(Request(page: 2, pageSize: 5), None);

        Assert.Equal(["Doc006", "Doc007", "Doc008", "Doc009", "Doc010"], result.Value!.Items.Select(d => d.LastName));
        Assert.Equal(12, result.Value.Total);
    }

    // Positive
    [Fact]
    public async Task The_controller_returns_the_lookup()
    {
        await AddManyAsync(3);

        var result = await new DoctorsController(_service).GetLookup(None);

        Assert.Equal(3, result.Value!.Count);
    }

    // Edge case: without [FromQuery] an API controller would look for the request in the body of a GET.
    [Fact]
    public void The_list_request_is_read_from_the_query_string()
    {
        var parameter = typeof(DoctorsController).GetMethod(nameof(DoctorsController.GetAll))!.GetParameters().First();

        Assert.IsType<FromQueryAttribute>(Assert.Single(parameter.GetCustomAttributes(typeof(FromQueryAttribute), inherit: false)));
        Assert.Equal(typeof(DoctorListRequest), parameter.ParameterType);
    }

    // Positive: the addresses.
    [Fact]
    public void The_list_and_the_lookup_are_gets_at_the_expected_addresses()
    {
        string? Template(string method) =>
            typeof(DoctorsController).GetMethod(method)!.GetCustomAttribute<HttpGetAttribute>()!.Template;

        Assert.Null(Template(nameof(DoctorsController.GetAll)));
        Assert.Equal("lookup", Template(nameof(DoctorsController.GetLookup)));
    }

    // ---- helpers ----

    private static DoctorListRequest Request(int page = 1, int pageSize = 10) => new() { Page = page, PageSize = pageSize };

    private static List<string> Problems(DoctorListRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage!).ToList();
    }

    private async Task<Doctor> AddAsync(
        string first, string last, string specialty = "Cardiology", int years = 5, decimal fee = 500,
        bool active = true, string? email = null)
    {
        var doctor = new Doctor
        {
            FirstName = first, LastName = last, Specialty = specialty, Qualification = "MBBS",
            YearsOfExperience = years, ConsultationFee = fee, IsActive = active, Email = email
        };
        _db.Doctors.Add(doctor);
        await _db.SaveChangesAsync();
        return doctor;
    }

    /// <summary>Doctors with the last names Doc001, Doc002 and so on, so that the order by name is the order added.</summary>
    private async Task AddManyAsync(int count, string specialty = "Cardiology")
    {
        _db.Doctors.AddRange(Enumerable.Range(1, count).Select(i => new Doctor
        {
            FirstName = "A", LastName = $"Doc{i:D3}", Specialty = specialty, Qualification = "MBBS"
        }));
        await _db.SaveChangesAsync();
    }

    private sealed class NoAppointments : IAppointmentsClient
    {
        public Task<int?> CountUpcomingForDoctorAsync(int doctorId, CancellationToken ct) => Task.FromResult<int?>(0);
    }
}
