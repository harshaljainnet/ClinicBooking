using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Domain;
using ClinicBooking.Doctors.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Tests;

/// <summary>The specialty and qualification lists, and how doctors are checked against them.</summary>
public sealed class MasterDataTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DoctorsDbContext _db;
    private readonly MasterDataService _master;
    private readonly DoctorService _doctors;

    public MasterDataTests()
    {
        _connection.Open();
        _db = new DoctorsDbContext(new DbContextOptionsBuilder<DoctorsDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        var repository = new MasterDataRepository(_db);
        _master = new MasterDataService(repository);
        _doctors = new DoctorService(new DoctorRepository(_db), repository, new NoAppointments(), TimeProvider.System);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Theory]
    [InlineData(MasterKind.Specialty)]
    [InlineData(MasterKind.Qualification)]
    public async Task A_new_value_is_added_and_listed(MasterKind kind)
    {
        var outcome = await _master.CreateAsync(kind, new() { Name = "  Something New  " }, None);

        Assert.True(outcome.Succeeded);
        Assert.Equal("Something New", outcome.Value!.Name);
        Assert.Contains((await _master.ListAsync(kind, None)), i => i.Name == "Something New" && i.DoctorCount == 0);
    }

    [Fact]
    public async Task The_starting_lists_include_the_paediatrics_qualification()
    {
        var all = await _master.ListAsync(MasterKind.Qualification, None);

        Assert.Contains(all, i => i.Name == "MBBS, MD, DM (Paediatrics)");
    }

    [Theory]
    [InlineData("cardiology")]
    [InlineData(" CARDIOLOGY ")]
    public async Task A_name_that_exists_is_refused_whatever_its_case(string name)
    {
        var outcome = await _master.CreateAsync(MasterKind.Specialty, new() { Name = name }, None);

        Assert.Equal(MasterError.Duplicate, outcome.Error);
    }

    [Fact]
    public async Task The_same_name_can_be_used_by_both_lists()
    {
        Assert.True((await _master.CreateAsync(MasterKind.Specialty, new() { Name = "BDS" }, None)).Succeeded);
    }

    [Theory]
    [InlineData("", MasterKind.Specialty)]
    [InlineData("   ", MasterKind.Qualification)]
    public async Task An_empty_name_is_refused(string name, MasterKind kind)
    {
        Assert.Equal(MasterError.Invalid, (await _master.CreateAsync(kind, new() { Name = name }, None)).Error);
    }

    [Theory]
    [InlineData(MasterKind.Specialty, 101)]
    [InlineData(MasterKind.Qualification, 201)]
    public async Task A_name_longer_than_the_column_is_refused(MasterKind kind, int length)
    {
        var outcome = await _master.CreateAsync(kind, new() { Name = new string('x', length) }, None);

        Assert.Equal(MasterError.Invalid, outcome.Error);
    }

    [Fact]
    public async Task An_unused_value_can_be_renamed_but_not_to_an_existing_name()
    {
        var id = (await _master.CreateAsync(MasterKind.Specialty, new() { Name = "Sleep Medicine" }, None)).Value!.Id;

        Assert.True((await _master.UpdateAsync(MasterKind.Specialty, id, new() { Name = "Sleep Science" }, None)).Succeeded);
        Assert.Equal(MasterError.Duplicate, (await _master.UpdateAsync(MasterKind.Specialty, id, new() { Name = "Cardiology" }, None)).Error);
        Assert.Contains(await _master.ListAsync(MasterKind.Specialty, None), i => i.Name == "Sleep Science");
    }

    [Fact]
    public async Task A_value_doctors_have_cannot_be_renamed_or_deleted_but_can_be_turned_off()
    {
        await AddDoctorAsync();
        var cardiology = (await _master.ListAsync(MasterKind.Specialty, None)).Single(i => i.Name == "Cardiology");
        Assert.Equal(1, cardiology.DoctorCount);

        var rename = await _master.UpdateAsync(MasterKind.Specialty, cardiology.Id, new() { Name = "Heart" }, None);
        var delete = await _master.DeleteAsync(MasterKind.Specialty, cardiology.Id, None);
        var off = await _master.UpdateAsync(MasterKind.Specialty, cardiology.Id, new() { Name = "Cardiology", IsActive = false }, None);

        Assert.Equal(MasterError.InUse, rename.Error);
        Assert.Equal(MasterError.InUse, delete.Error);
        Assert.True(off.Succeeded);
    }

    [Fact]
    public async Task An_unused_value_can_be_deleted()
    {
        var id = (await _master.CreateAsync(MasterKind.Qualification, new() { Name = "Fellowship" }, None)).Value!.Id;

        Assert.True((await _master.DeleteAsync(MasterKind.Qualification, id, None)).Succeeded);

        Assert.DoesNotContain(await _master.ListAsync(MasterKind.Qualification, None), i => i.Id == id && i.Name == "Fellowship");
        Assert.Equal(MasterError.NotFound, (await _master.DeleteAsync(MasterKind.Qualification, id, None)).Error);
    }

    [Fact]
    public async Task An_unknown_value_is_not_found()
    {
        Assert.Equal(MasterError.NotFound, (await _master.UpdateAsync(MasterKind.Specialty, 999, new() { Name = "X" }, None)).Error);
    }

    [Fact]
    public async Task A_turned_off_value_is_not_offered_and_cannot_be_given_to_a_new_doctor()
    {
        var ent = (await _master.ListAsync(MasterKind.Specialty, None)).Single(i => i.Name == "ENT");
        await _master.UpdateAsync(MasterKind.Specialty, ent.Id, new() { Name = "ENT", IsActive = false }, None);

        Assert.DoesNotContain("ENT", (await _doctors.GetOptionsAsync(None)).Specialties);
        var request = Request("a@dummyclinicappdemo.com");
        request.Specialty = "ENT";
        Assert.Equal(DoctorError.InvalidOption, (await _doctors.CreateAsync(request, None)).Error);
    }

    [Fact]
    public async Task A_doctor_can_keep_a_value_that_was_turned_off()
    {
        var id = await AddDoctorAsync();
        var cardiology = (await _master.ListAsync(MasterKind.Specialty, None)).Single(i => i.Name == "Cardiology");
        await _master.UpdateAsync(MasterKind.Specialty, cardiology.Id, new() { Name = "Cardiology", IsActive = false }, None);
        var request = Request("ravi@dummyclinicappdemo.com");
        request.ConsultationFee = 700;

        Assert.True((await _doctors.UpdateAsync(id, request, None)).Succeeded);
    }

    [Fact]
    public async Task A_value_added_on_the_screen_can_be_given_to_a_doctor()
    {
        await _master.CreateAsync(MasterKind.Qualification, new() { Name = "MBBS, DNB (Neonatology)" }, None);
        var request = Request("neo@dummyclinicappdemo.com");
        request.Qualification = "MBBS, DNB (Neonatology)";

        Assert.True((await _doctors.CreateAsync(request, None)).Succeeded);
    }

    [Fact]
    public async Task Deleting_all_doctors_keeps_the_lists()
    {
        await AddDoctorAsync();

        await _doctors.DeleteAllAsync(None);

        Assert.NotEmpty(await _master.ListAsync(MasterKind.Specialty, None));
        Assert.NotEmpty(await _master.ListAsync(MasterKind.Qualification, None));
    }

    private async Task<int> AddDoctorAsync() => (await _doctors.CreateAsync(Request("ravi@dummyclinicappdemo.com"), None)).Value!.Id;

    private static DoctorRequest Request(string email) =>
        new() { FirstName = "Ravi", LastName = "Kumar", Specialty = "Cardiology", Qualification = "MBBS", Email = email };

    private sealed class NoAppointments : IAppointmentsClient
    {
        public Task<int?> CountUpcomingForDoctorAsync(int doctorId, CancellationToken ct) => Task.FromResult<int?>(0);
    }
}
