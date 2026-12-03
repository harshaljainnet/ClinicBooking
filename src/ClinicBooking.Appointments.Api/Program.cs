using System.Text.Json.Serialization;
using ClinicBooking.Appointments.Api.Booking;
using ClinicBooking.Appointments.Api.Clients;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppointmentsDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ClinicBooking")));

// Doctors and patients belong to other services; we only ask them whether a record exists.
var timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Services:TimeoutSeconds", 5));
builder.Services.AddHttpClient<IDoctorsClient, DoctorsClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:Doctors"] ?? throw new InvalidOperationException("Services:Doctors is not configured."));
    c.Timeout = timeout;
});
builder.Services.AddHttpClient<IPatientsClient, PatientsClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:Patients"] ?? throw new InvalidOperationException("Services:Patients is not configured."));
    c.Timeout = timeout;
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<BookingService>();

builder.Services.AddExceptionHandler<DependencyExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<AppointmentsDbContext>("database");

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapHealthChecks("/health");

app.MapControllers();

app.Run();
