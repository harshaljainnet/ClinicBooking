using ClinicBooking.Web.Components;
using ClinicBooking.Web.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddMudServices();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.TryAddSingleton(TimeProvider.System);

var apis = builder.Configuration.GetSection("Apis");
var timeout = TimeSpan.FromSeconds(apis.GetValue("TimeoutSeconds", 3));

void AddApiClient<TClient>(string name) where TClient : ApiClientBase
    => builder.Services.AddHttpClient<TClient>(client =>
    {
        client.BaseAddress = new Uri(apis[name] ?? throw new InvalidOperationException($"Apis:{name} is not configured."));
        client.Timeout = timeout;
    });

AddApiClient<DoctorsApiClient>("Doctors");
AddApiClient<MasterDataApiClient>("Doctors");
AddApiClient<PatientsApiClient>("Patients");
AddApiClient<AppointmentsApiClient>("Appointments");

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
