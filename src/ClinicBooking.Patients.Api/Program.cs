using ClinicBooking.Patients.Api.Clients;
using ClinicBooking.Patients.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<PatientsDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ClinicBooking")));

// Before deleting a patient we ask the Appointments service whether they still have bookings.
builder.Services.AddHttpClient<IAppointmentsClient, AppointmentsClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:Appointments"] ?? throw new InvalidOperationException("Services:Appointments is not configured."));
    c.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Services:TimeoutSeconds", 5));
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<PatientsDbContext>("database");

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
