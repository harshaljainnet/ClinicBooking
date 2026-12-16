using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;
using ClinicBooking.Appointments.Api.Controllers;
using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ClinicBooking.Appointments.Tests;

/// <summary>
/// Listing appointments one page at a time, and the counts for the home page.
/// "Now" in these tests is Tuesday 1 December 2026, 10:00.
/// </summary>
public sealed class AppointmentPagingTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTime Now = BookingFixture.Now;

    private readonly BookingFixture _f = new();

    public void Dispose() => _f.Dispose();

    // ---- the page ----

    // Positive
    [Fact]
    public async Task Without_asking_for_a_page_the_first_25_come_by_time()
    {
        await AddManyAsync(30);

        var page = await _f.Service.ListAsync(new AppointmentListRequest(), None);

        Assert.Equal(25, page.Items.Count);
        Assert.Equal((30, 1, 25), (page.Total, page.Page, page.PageSize));
        Assert.Equal((At(1), At(25)), (page.Items[0].StartsAt, page.Items[^1].StartsAt));
    }

    // Positive
    [Fact]
    public async Task The_second_page_has_the_rest()
    {
        await AddManyAsync(30);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { Page = 2 }, None);

        Assert.Equal(Enumerable.Range(26, 5).Select(At), page.Items.Select(a => a.StartsAt));
        Assert.Equal(30, page.Total);
    }

    // Positive
    [Fact]
    public async Task A_page_in_the_middle_has_the_right_appointments()
    {
        await AddManyAsync(35);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { Page = 2, PageSize = 10 }, None);

        Assert.Equal(Enumerable.Range(11, 10).Select(At), page.Items.Select(a => a.StartsAt));
    }

    // Positive
    [Fact]
    public async Task The_last_page_may_be_short()
    {
        await AddManyAsync(23);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { Page = 3, PageSize = 10 }, None);

        Assert.Equal(Enumerable.Range(21, 3).Select(At), page.Items.Select(a => a.StartsAt));
        Assert.Equal(23, page.Total);
    }

    // Edge case: when the appointments fill the pages exactly, the page after the last is empty.
    [Fact]
    public async Task When_the_pages_are_exactly_full_the_next_one_is_empty()
    {
        await AddManyAsync(20);

        var second = await _f.Service.ListAsync(new AppointmentListRequest { Page = 2, PageSize = 10 }, None);
        var third = await _f.Service.ListAsync(new AppointmentListRequest { Page = 3, PageSize = 10 }, None);

        Assert.Equal(10, second.Items.Count);
        Assert.Empty(third.Items);
        Assert.Equal(20, third.Total);
    }

    // Edge case: the smallest page size.
    [Fact]
    public async Task A_page_can_hold_a_single_appointment()
    {
        await AddManyAsync(5);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { Page = 3, PageSize = 1 }, None);

        Assert.Equal(At(3), Assert.Single(page.Items).StartsAt);
    }

    // Edge case: the biggest page size.
    [Fact]
    public async Task A_page_can_hold_100_appointments()
    {
        await AddManyAsync(101);

        var first = await _f.Service.ListAsync(new AppointmentListRequest { PageSize = 100 }, None);
        var second = await _f.Service.ListAsync(new AppointmentListRequest { Page = 2, PageSize = 100 }, None);

        Assert.Equal(100, first.Items.Count);
        Assert.Equal(At(101), Assert.Single(second.Items).StartsAt);
    }

    // Edge case: going through all the pages shows every appointment once.
    [Fact]
    public async Task All_the_pages_together_show_every_appointment_exactly_once()
    {
        await AddManyAsync(37);

        var ids = new List<int>();
        for (var page = 1; page <= 4; page++)
            ids.AddRange((await _f.Service.ListAsync(new AppointmentListRequest { Page = page, PageSize = 10 }, None)).Items.Select(a => a.Id));

        Assert.Equal(37, ids.Count);
        Assert.Equal(37, ids.Distinct().Count());
    }

    // Edge case: a page past the end is not an error. It has no appointments and the right total.
    [Theory]
    [InlineData(2)]
    [InlineData(99)]
    [InlineData(int.MaxValue)] // the number of rows to skip would not fit in an int
    public async Task A_page_past_the_end_is_empty_with_the_right_total(int pageNumber)
    {
        await AddManyAsync(5);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { Page = pageNumber, PageSize = 10 }, None);

        Assert.Empty(page.Items);
        Assert.Equal((5, pageNumber, 10), (page.Total, page.Page, page.PageSize));
    }

    // Edge case
    [Fact]
    public async Task With_no_appointments_the_page_is_empty_and_the_total_is_zero()
    {
        var page = await _f.Service.ListAsync(new AppointmentListRequest(), None);

        Assert.Empty(page.Items);
        Assert.Equal((0, 1), (page.Total, page.Page));
    }

    // Edge case: reading a list must not leave the appointments tracked for changes.
    [Fact]
    public async Task Listing_does_not_track_the_appointments()
    {
        await AddManyAsync(3);
        _f.Db.ChangeTracker.Clear();

        await _f.Service.ListAsync(new AppointmentListRequest(), None);

        Assert.Empty(_f.Db.ChangeTracker.Entries());
    }

    // Positive: a cancelled appointment comes with who cancelled it and why.
    [Fact]
    public async Task The_page_carries_the_details_of_each_appointment()
    {
        await _f.AddAsync(1, 2, Tomorrow(9), AppointmentStatus.Cancelled, CancelledBy.Clinic, "Power cut", "Meera Iyer", "Noah Garcia");

        var found = Assert.Single((await _f.Service.ListAsync(new AppointmentListRequest(), None)).Items);

        Assert.Equal((1, 2, "Meera Iyer", "Noah Garcia"), (found.DoctorId, found.PatientId, found.DoctorName, found.PatientName));
        Assert.Equal((AppointmentStatus.Cancelled, CancelledBy.Clinic, "Power cut"), (found.Status, found.CancelledBy, found.CancelReason));
        Assert.Equal(Tomorrow(9).AddMinutes(30), found.EndsAt);
    }

    // ---- filters ----

    // Positive
    [Fact]
    public async Task The_doctor_filter_keeps_only_that_doctors_appointments()
    {
        await _f.AddAsync(1, 1, Tomorrow(9));
        await _f.AddAsync(2, 2, Tomorrow(9));
        await _f.AddAsync(1, 2, Tomorrow(10));

        var page = await _f.Service.ListAsync(new AppointmentListRequest { DoctorId = 1 }, None);

        Assert.Equal([Tomorrow(9), Tomorrow(10)], page.Items.Select(a => a.StartsAt));
        Assert.All(page.Items, a => Assert.Equal(1, a.DoctorId));
        Assert.Equal(2, page.Total);
    }

    // Positive
    [Fact]
    public async Task The_patient_filter_keeps_only_that_patients_appointments()
    {
        await _f.AddAsync(1, 1, Tomorrow(9));
        await _f.AddAsync(2, 2, Tomorrow(9));
        await _f.AddAsync(2, 1, Tomorrow(10));

        var page = await _f.Service.ListAsync(new AppointmentListRequest { PatientId = 2 }, None);

        Assert.Equal(2, Assert.Single(page.Items).DoctorId);
    }

    // Negative: an id nobody has.
    [Fact]
    public async Task A_doctor_with_no_appointments_gives_an_empty_page()
    {
        await AddManyAsync(3);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { DoctorId = 999 }, None);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.Total);
    }

    // Positive
    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task The_status_filter_keeps_only_that_status(AppointmentStatus status)
    {
        var all = Enum.GetValues<AppointmentStatus>();
        for (var i = 0; i < all.Length; i++)
            await _f.AddAsync(1, 1, Tomorrow(9).AddMinutes(30 * i), all[i]);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { Status = status }, None);

        Assert.Equal(status, Assert.Single(page.Items).Status);
        Assert.Equal(1, page.Total);
    }

    // Edge case: no status means every status.
    [Fact]
    public async Task Without_a_status_every_status_is_listed()
    {
        var all = Enum.GetValues<AppointmentStatus>();
        for (var i = 0; i < all.Length; i++)
            await _f.AddAsync(1, 1, Tomorrow(9).AddMinutes(30 * i), all[i]);

        Assert.Equal(all.Length, (await _f.Service.ListAsync(new AppointmentListRequest(), None)).Total);
    }

    // Edge case: From and To are whole days and both are included.
    [Theory]
    [InlineData("2026-12-03", "2026-12-03", 2)] // one day: both its slots
    [InlineData("2026-12-02", "2026-12-03", 4)] // two days, both ends included
    [InlineData("2026-12-03", null, 3)]         // from a day on: the 3rd (twice) and the 4th
    [InlineData(null, "2026-12-02", 3)]         // up to a day: the 1st and the 2nd (twice)
    [InlineData("2026-12-05", "2026-12-09", 0)] // days without appointments
    [InlineData("2026-12-04", "2026-12-02", 0)] // from after to
    [InlineData(null, null, 6)]                 // no range
    public async Task The_date_range_covers_whole_days(string? from, string? to, int expected)
    {
        foreach (var day in new[] { 1, 2, 3, 4 })
            await _f.AddAsync(1, 1, new DateTime(2026, 12, day, 9, 0, 0));
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 2, 16, 30, 0)); // the last slot of the 2nd
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 3, 16, 30, 0)); // the last slot of the 3rd

        var page = await _f.Service.ListAsync(new AppointmentListRequest
        {
            From = from is null ? null : DateOnly.Parse(from),
            To = to is null ? null : DateOnly.Parse(to)
        }, None);

        Assert.Equal(expected, page.Total);
        Assert.Equal(expected, page.Items.Count);
    }

    // Positive: the page's Today and Upcoming choices as the API sees them. Today is 1 December (see Now).
    [Theory]
    [InlineData(WhenFilterKind.Today, 2)]    // the 9:00 and 16:30 slots of today, not the days around it
    [InlineData(WhenFilterKind.Upcoming, 3)] // tomorrow, and the days after, but not today
    public async Task Today_and_upcoming_pick_the_right_days(WhenFilterKind kind, int expected)
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 11, 30, 9, 0, 0));  // yesterday
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, 9, 0, 0));   // today
        await _f.AddAsync(2, 2, new DateTime(2026, 12, 1, 16, 30, 0)); // today, last slot
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 2, 9, 0, 0));   // tomorrow
        await _f.AddAsync(2, 2, new DateTime(2026, 12, 20, 9, 0, 0));  // later
        await _f.AddAsync(3, 1, new DateTime(2027, 3, 3, 9, 0, 0));    // next year

        var (from, to) = ClinicBooking.Web.Models.WhenFilters.Range(
            kind == WhenFilterKind.Today ? ClinicBooking.Web.Models.WhenFilter.Today : ClinicBooking.Web.Models.WhenFilter.Upcoming,
            new DateTimeOffset(Now));
        var page = await _f.Service.ListAsync(new AppointmentListRequest { From = from, To = to }, None);

        Assert.Equal(expected, page.Total);
    }

    public enum WhenFilterKind { Today, Upcoming }

    // Edge case: Today with the Scheduled status leaves out today's cancelled appointment.
    [Fact]
    public async Task Today_with_the_scheduled_status_leaves_out_other_statuses()
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, 9, 0, 0), AppointmentStatus.Scheduled);
        await _f.AddAsync(2, 2, new DateTime(2026, 12, 1, 9, 30, 0), AppointmentStatus.Cancelled);

        var (from, to) = ClinicBooking.Web.Models.WhenFilters.Range(ClinicBooking.Web.Models.WhenFilter.Today, new DateTimeOffset(Now));
        var page = await _f.Service.ListAsync(new AppointmentListRequest { Status = AppointmentStatus.Scheduled, From = from, To = to }, None);

        Assert.Equal(1, page.Total);
    }

    // Edge case: the very start and the very end of a day belong to that day.
    [Fact]
    public async Task Midnight_belongs_to_the_day_that_starts_there()
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 2, 0, 0, 0));
        await _f.AddAsync(2, 2, new DateTime(2026, 12, 2, 23, 59, 59));
        await _f.AddAsync(3, 1, new DateTime(2026, 12, 3, 0, 0, 0));

        var second = await _f.Service.ListAsync(new AppointmentListRequest { From = new DateOnly(2026, 12, 2), To = new DateOnly(2026, 12, 2) }, None);

        Assert.Equal(2, second.Total);
    }

    // Positive
    [Fact]
    public async Task Filters_work_together()
    {
        await _f.AddAsync(1, 1, Tomorrow(9), AppointmentStatus.Scheduled);
        await _f.AddAsync(1, 2, Tomorrow(10), AppointmentStatus.Cancelled);
        await _f.AddAsync(2, 1, Tomorrow(10), AppointmentStatus.Scheduled);
        await _f.AddAsync(1, 1, Tomorrow(9).AddDays(3), AppointmentStatus.Scheduled); // Friday, outside the range

        var page = await _f.Service.ListAsync(new AppointmentListRequest
        {
            DoctorId = 1, Status = AppointmentStatus.Scheduled,
            From = DateOnly.FromDateTime(Tomorrow(9)), To = DateOnly.FromDateTime(Tomorrow(9))
        }, None);

        Assert.Equal(Tomorrow(9), Assert.Single(page.Items).StartsAt);
        Assert.Equal(1, page.Total);
    }

    // Edge case: the total is of the appointments that match, not of the page and not of everyone.
    [Fact]
    public async Task The_total_counts_the_matching_appointments_not_the_page()
    {
        await AddManyAsync(12, doctorId: 1);
        await AddManyAsync(8, doctorId: 2, patientId: 2);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { DoctorId = 1, Page = 3, PageSize = 5 }, None);

        Assert.Equal(2, page.Items.Count);
        Assert.Equal(12, page.Total);
    }

    // Edge case: a page past the end of the matches, though there are more appointments in all.
    [Fact]
    public async Task A_page_past_the_end_of_the_matches_is_empty()
    {
        await AddManyAsync(3, doctorId: 1);
        await AddManyAsync(30, doctorId: 2, patientId: 2);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { DoctorId = 1, Page = 2, PageSize = 25 }, None);

        Assert.Empty(page.Items);
        Assert.Equal(3, page.Total);
    }

    // ---- order ----

    // Positive
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task By_when_means_by_start_time(bool descending)
    {
        var times = new[] { Tomorrow(11), Tomorrow(9), Tomorrow(10), Tomorrow(9).AddDays(1) };
        for (var i = 0; i < times.Length; i++) await _f.AddAsync(1, 1, times[i]);

        var page = await _f.Service.ListAsync(new AppointmentListRequest { SortBy = AppointmentSort.When, Descending = descending }, None);

        Assert.Equal(descending ? times.OrderByDescending(t => t) : times.Order(), page.Items.Select(a => a.StartsAt));
    }

    // Positive: appointments of the same doctor come by time.
    [Theory]
    [InlineData(false, new[] { "Bose 09", "Mehta 09", "Mehta 11", "Rao 10" })]
    [InlineData(true, new[] { "Rao 10", "Mehta 09", "Mehta 11", "Bose 09" })]
    public async Task By_doctor_means_by_doctor_name_then_time(bool descending, string[] expected)
    {
        await _f.AddAsync(1, 1, Tomorrow(11), doctorName: "Mehta");
        await _f.AddAsync(2, 2, Tomorrow(10), doctorName: "Rao");
        await _f.AddAsync(1, 3, Tomorrow(9), doctorName: "Mehta");
        await _f.AddAsync(3, 4, Tomorrow(9), doctorName: "Bose");

        var page = await _f.Service.ListAsync(new AppointmentListRequest { SortBy = AppointmentSort.Doctor, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(a => $"{a.DoctorName} {a.StartsAt:HH}"));
    }

    // Positive
    [Theory]
    [InlineData(false, new[] { "Ananya 09", "Ananya 11", "Zoya 10" })]
    [InlineData(true, new[] { "Zoya 10", "Ananya 09", "Ananya 11" })]
    public async Task By_patient_means_by_patient_name_then_time(bool descending, string[] expected)
    {
        await _f.AddAsync(1, 1, Tomorrow(11), patientName: "Ananya");
        await _f.AddAsync(2, 2, Tomorrow(10), patientName: "Zoya");
        await _f.AddAsync(3, 1, Tomorrow(9), patientName: "Ananya");

        var page = await _f.Service.ListAsync(new AppointmentListRequest { SortBy = AppointmentSort.Patient, Descending = descending }, None);

        Assert.Equal(expected, page.Items.Select(a => $"{a.PatientName} {a.StartsAt:HH}"));
    }

    // Edge case: appointments that compare equal are ordered by id, even when the order is descending.
    [Theory]
    [InlineData(AppointmentSort.When, false)]
    [InlineData(AppointmentSort.When, true)]
    [InlineData(AppointmentSort.Doctor, false)]
    [InlineData(AppointmentSort.Doctor, true)]
    [InlineData(AppointmentSort.Patient, false)]
    [InlineData(AppointmentSort.Patient, true)]
    public async Task Appointments_that_compare_equal_never_swap_places_between_pages(AppointmentSort sort, bool descending)
    {
        // Different doctors and patients, all with the same names and at the same time.
        for (var i = 1; i <= 15; i++) await _f.AddAsync(i, i, Tomorrow(9));

        var ids = new List<int>();
        for (var page = 1; page <= 3; page++)
            ids.AddRange((await _f.Service.ListAsync(new AppointmentListRequest { SortBy = sort, Descending = descending, Page = page, PageSize = 5 }, None)).Items.Select(a => a.Id));

        Assert.Equal(ids.Order().ToList(), ids);
        Assert.Equal(15, ids.Distinct().Count());
    }

    // Edge case: the pages of a sorted list put together are the whole list in that order.
    [Fact]
    public async Task Pages_of_a_sorted_list_put_together_are_the_whole_sorted_list()
    {
        var names = new[] { "Mehta", "Bose", "Rao", "Iyer", "Nair", "Kapoor", "Desai", "Shah" };
        for (var i = 0; i < names.Length; i++) await _f.AddAsync(i + 1, i + 1, Tomorrow(9), doctorName: names[i]);

        var all = new List<string>();
        for (var page = 1; page <= 3; page++)
            all.AddRange((await _f.Service.ListAsync(new AppointmentListRequest { SortBy = AppointmentSort.Doctor, Descending = true, Page = page, PageSize = 3 }, None)).Items.Select(a => a.DoctorName));

        Assert.Equal(names.OrderByDescending(n => n), all);
    }

    // Edge case: the order is applied to the filtered appointments, before the page is cut.
    [Fact]
    public async Task Order_and_filter_apply_before_the_page_is_cut()
    {
        await _f.AddAsync(1, 1, Tomorrow(9), doctorName: "Mehta");
        await _f.AddAsync(2, 2, Tomorrow(10), doctorName: "Zed", status: AppointmentStatus.Cancelled);
        await _f.AddAsync(3, 3, Tomorrow(11), doctorName: "Rao");
        await _f.AddAsync(4, 4, Tomorrow(12), doctorName: "Bose");

        var page = await _f.Service.ListAsync(new AppointmentListRequest
        {
            Status = AppointmentStatus.Scheduled, SortBy = AppointmentSort.Doctor, Descending = true, PageSize = 2
        }, None);

        Assert.Equal(["Rao", "Mehta"], page.Items.Select(a => a.DoctorName));
        Assert.Equal(3, page.Total);
    }

    // Edge case: SQLite hands back rows that tie in the order they were added, so the tests above cannot tell whether the
    // query itself breaks ties. SQL Server may return tied rows in any order, so the Id must be the last term of ORDER BY.
    [Theory]
    [InlineData(AppointmentSort.When, false)]
    [InlineData(AppointmentSort.When, true)]
    [InlineData(AppointmentSort.Doctor, false)]
    [InlineData(AppointmentSort.Doctor, true)]
    [InlineData(AppointmentSort.Patient, false)]
    [InlineData(AppointmentSort.Patient, true)]
    public async Task The_page_query_ends_its_order_by_with_the_id(AppointmentSort sort, bool descending)
    {
        await AddManyAsync(6); // with no rows the page query is not even run
        var sql = new List<string>();
        await using var logged = new AppointmentsDbContext(new DbContextOptionsBuilder<AppointmentsDbContext>()
            .UseSqlite(_f.Db.Database.GetDbConnection())
            .LogTo(sql.Add, [RelationalEventId.CommandExecuted]).Options);

        await new AppointmentRepository(logged).ListAsync(new AppointmentListRequest { SortBy = sort, Descending = descending, PageSize = 5 }, None);

        var orderBy = Regex.Match(Assert.Single(sql, text => text.Contains("ORDER BY")), @"ORDER BY (.*?)\s+LIMIT", RegexOptions.Singleline);
        Assert.True(orderBy.Success);
        Assert.Matches(@"\.""Id""$", orderBy.Groups[1].Value.Trim());
    }

    // ---- the counts for the home page ----

    // Positive
    [Fact]
    public async Task With_no_appointments_both_counts_are_zero() =>
        Assert.Equal(new AppointmentSummary(0, 0), await _f.Service.GetSummaryAsync(None));

    // Positive: every scheduled appointment of today counts as today only. Upcoming starts tomorrow, as on the Appointments page.
    [Theory]
    [InlineData(0, 0, 1, 0)]    // 00:00 today: the first moment of the day, long over
    [InlineData(9, 0, 1, 0)]    // an hour ago
    [InlineData(10, 0, 1, 0)]   // right now
    [InlineData(10, 30, 1, 0)]  // in half an hour: still to come, but today
    [InlineData(23, 30, 1, 0)]  // the end of the day
    public async Task Todays_appointments_count_as_today_and_never_as_upcoming(int hour, int minute, int today, int upcoming)
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, hour, minute, 0));

        Assert.Equal(new AppointmentSummary(today, upcoming), await _f.Service.GetSummaryAsync(None));
    }

    // Positive
    [Theory]
    [InlineData(2026, 12, 2, 0, 0)]    // the first moment of tomorrow is not today
    [InlineData(2026, 12, 2, 9, 0)]
    [InlineData(2027, 2, 28, 9, 0)]    // far ahead
    public async Task Future_days_are_upcoming_but_not_today(int year, int month, int day, int hour, int minute)
    {
        await _f.AddAsync(1, 1, new DateTime(year, month, day, hour, minute, 0));

        Assert.Equal(new AppointmentSummary(0, 1), await _f.Service.GetSummaryAsync(None));
    }

    // Negative: past days are neither, even when still marked scheduled.
    [Theory]
    [InlineData(2026, 11, 30, 23, 59)] // the last minute of yesterday
    [InlineData(2026, 11, 30, 9, 0)]
    [InlineData(2025, 1, 1, 9, 0)]
    public async Task Past_days_are_neither_today_nor_upcoming(int year, int month, int day, int hour, int minute)
    {
        await _f.AddAsync(1, 1, new DateTime(year, month, day, hour, minute, 0));

        Assert.Equal(new AppointmentSummary(0, 0), await _f.Service.GetSummaryAsync(None));
    }

    // Negative: only scheduled appointments are counted.
    [Theory]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task Appointments_that_are_not_scheduled_are_not_counted(AppointmentStatus status)
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, 9, 0, 0), status);   // earlier today
        await _f.AddAsync(2, 2, new DateTime(2026, 12, 1, 15, 0, 0), status);  // later today
        await _f.AddAsync(3, 3, Tomorrow(9), status);

        Assert.Equal(new AppointmentSummary(0, 0), await _f.Service.GetSummaryAsync(None));
    }

    // Positive: a day with everything.
    [Fact]
    public async Task The_counts_add_up_over_a_mix_of_appointments()
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, 9, 0, 0));                          // today, over
        await _f.AddAsync(2, 2, new DateTime(2026, 12, 1, 11, 0, 0));                         // today, to come
        await _f.AddAsync(3, 3, new DateTime(2026, 12, 1, 16, 30, 0));                        // today, to come
        await _f.AddAsync(4, 4, new DateTime(2026, 12, 1, 12, 0, 0), AppointmentStatus.Cancelled);
        await _f.AddAsync(1, 1, Tomorrow(9));                                                 // tomorrow
        await _f.AddAsync(1, 2, Tomorrow(9).AddDays(2));                                      // later
        await _f.AddAsync(2, 1, new DateTime(2026, 11, 20, 9, 0, 0));                         // long ago, still scheduled

        Assert.Equal(new AppointmentSummary(Today: 3, Upcoming: 2), await _f.Service.GetSummaryAsync(None));
    }

    // Edge case: the counts follow the clinic's clock, so they change when the day does.
    [Fact]
    public async Task The_counts_use_the_clock_of_the_service()
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, 17, 0, 0));

        // On the 1st it is today.
        Assert.Equal(new AppointmentSummary(1, 0), await _f.Service.GetSummaryAsync(None));

        var earlier = new AppointmentService(new AppointmentRepository(_f.Db), _f.Doctors, _f.Patients,
            new FixedClock(new DateTime(2026, 11, 30, 23, 59, 0)));

        // One minute before midnight the day before, it is upcoming.
        Assert.Equal(new AppointmentSummary(0, 1), await earlier.GetSummaryAsync(None));

        var next = new AppointmentService(new AppointmentRepository(_f.Db), _f.Doctors, _f.Patients,
            new FixedClock(new DateTime(2026, 12, 2, 0, 0, 0)));

        // The next day it is over: neither.
        Assert.Equal(new AppointmentSummary(0, 0), await next.GetSummaryAsync(None));
    }

    // ---- what may be asked ----

    // Positive
    [Fact]
    public void By_default_the_first_page_of_25_by_time_is_asked_for()
    {
        var request = new AppointmentListRequest();

        Assert.Equal((1, 25, AppointmentSort.When, false), (request.Page, request.PageSize, request.SortBy, request.Descending));
        Assert.Null(request.DoctorId);
        Assert.Null(request.PatientId);
        Assert.Null(request.Status);
        Assert.Null(request.From);
        Assert.Null(request.To);
        Assert.Empty(Problems(request));
    }

    // Positive: the edges of what is accepted.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 100)]
    [InlineData(7, 25)]
    public void These_pages_are_accepted(int page, int pageSize) =>
        Assert.Empty(Problems(new AppointmentListRequest { Page = page, PageSize = pageSize }));

    // Negative
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void A_page_number_below_1_is_refused(int page) =>
        Assert.Equal("The page number must be 1 or more.", Assert.Single(Problems(new AppointmentListRequest { Page = page })));

    // Negative
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(101)]
    [InlineData(100000)]
    public void A_page_size_outside_1_to_100_is_refused(int pageSize) =>
        Assert.Equal("The page size must be between 1 and 100.", Assert.Single(Problems(new AppointmentListRequest { PageSize = pageSize })));

    // Negative
    [Fact]
    public void An_order_that_does_not_exist_is_refused() =>
        Assert.Equal("Sort by When, Doctor or Patient.", Assert.Single(Problems(new AppointmentListRequest { SortBy = (AppointmentSort)99 })));

    // Negative: every mistake is reported, not only the first.
    [Fact]
    public void Several_mistakes_are_all_reported() =>
        Assert.Equal(3, Problems(new AppointmentListRequest { Page = 0, PageSize = 500, SortBy = (AppointmentSort)42 }).Count);

    // Edge case: how many rows come before a page.
    [Theory]
    [InlineData(1, 25, 0L)]
    [InlineData(2, 25, 25L)]
    [InlineData(3, 10, 20L)]
    [InlineData(0, 10, 0L)]   // never negative, even when the page was not checked
    [InlineData(-5, 10, 0L)]
    [InlineData(int.MaxValue, 100, 214748364600L)]
    public void The_rows_before_a_page_never_overflow(int page, int pageSize, long expected) =>
        Assert.Equal(expected, new AppointmentListRequest { Page = page, PageSize = pageSize }.RowsBefore);

    // ---- the controller ----

    // Positive
    [Fact]
    public async Task The_controller_returns_the_page_from_the_service()
    {
        await AddManyAsync(12);

        var result = await new AppointmentsController(_f.Service).GetAll(new AppointmentListRequest { Page = 2, PageSize = 5 }, None);

        Assert.Equal(Enumerable.Range(6, 5).Select(At), result.Value!.Items.Select(a => a.StartsAt));
        Assert.Equal(12, result.Value.Total);
    }

    // Positive
    [Fact]
    public async Task The_controller_returns_the_summary()
    {
        await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, 15, 0, 0)); // today
        await _f.AddAsync(2, 2, Tomorrow(9));                           // upcoming

        var result = await new AppointmentsController(_f.Service).GetSummary(None);

        Assert.Equal(new AppointmentSummary(1, 1), result.Value);
    }

    // Edge case: without [FromQuery] an API controller would look for the request in the body of a GET.
    [Fact]
    public void The_list_request_is_read_from_the_query_string()
    {
        var parameter = typeof(AppointmentsController).GetMethod(nameof(AppointmentsController.GetAll))!.GetParameters().First();

        Assert.IsType<FromQueryAttribute>(Assert.Single(parameter.GetCustomAttributes(typeof(FromQueryAttribute), inherit: false)));
        Assert.Equal(typeof(AppointmentListRequest), parameter.ParameterType);
    }

    // Positive: the addresses.
    [Fact]
    public void The_list_and_the_summary_are_gets_at_the_expected_addresses()
    {
        string? Template(string method) =>
            typeof(AppointmentsController).GetMethod(method)!.GetCustomAttribute<HttpGetAttribute>()!.Template;

        Assert.Null(Template(nameof(AppointmentsController.GetAll)));
        Assert.Equal("summary", Template(nameof(AppointmentsController.GetSummary)));
    }

    // ---- helpers ----

    private static List<string> Problems(AppointmentListRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage!).ToList();
    }

    /// <summary>The start time of the n-th appointment made by <see cref="AddManyAsync"/>: half an hour apart from tomorrow 09:00.</summary>
    private static DateTime At(int n) => BookingFixture.Tomorrow9.AddMinutes(30 * (n - 1));

    private static DateTime Tomorrow(int hour) => BookingFixture.Tomorrow9.Date.AddHours(hour);

    private async Task AddManyAsync(int count, int doctorId = 1, int patientId = 1)
    {
        _f.Db.Appointments.AddRange(Enumerable.Range(1, count).Select(n => new Appointment
        {
            DoctorId = doctorId, PatientId = patientId, DoctorName = "Doctor", PatientName = "Patient", StartsAt = At(n)
        }));
        await _f.Db.SaveChangesAsync();
    }
}
