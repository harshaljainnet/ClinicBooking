using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("ClinicBooking");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'ClinicBooking' is not configured. For development run database/set-connection.ps1; " +
        "elsewhere set the ConnectionStrings__ClinicBooking environment variable.");
}

builder.Services.AddDbContext<DoctorsDbContext>(options =>
    options.UseSqlServer(connectionString, sql =>
        sql.MigrationsHistoryTable("__EFMigrationsHistory", DoctorsDbContext.Schema)));

// Before deleting a doctor we ask the Appointments service whether they still have bookings.
builder.Services.AddHttpClient<IAppointmentsClient, AppointmentsClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:Appointments"] ?? throw new InvalidOperationException("Services:Appointments is not configured."));
    c.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Services:TimeoutSeconds", 5));
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IDoctorRepository, DoctorRepository>();
builder.Services.AddScoped<IMasterDataRepository, MasterDataRepository>();
builder.Services.AddScoped<DoctorService>();
builder.Services.AddScoped<MasterDataService>();

builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<DoctorsDbContext>("database");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapHealthChecks("/health");

app.MapControllers();

app.Run();
