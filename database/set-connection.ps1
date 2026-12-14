# Saves the database connection string in .NET user secrets for the three APIs.
# Run once per machine:  .\database\set-connection.ps1
# For another server:    .\database\set-connection.ps1 -ConnectionString "Server=...;Database=ClinicBooking;..."
param(
    [string]$ConnectionString = 'Server=(localdb)\MSSQLLocalDB;Database=ClinicBooking;Trusted_Connection=True;TrustServerCertificate=True'
)
$ErrorActionPreference = 'Stop'
$src = Join-Path (Split-Path $PSScriptRoot) 'src'

foreach ($service in 'Doctors', 'Patients', 'Appointments') {
    dotnet user-secrets set "ConnectionStrings:ClinicBooking" $ConnectionString --project "$src\ClinicBooking.$service.Api" | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Error "Could not save the secret for ClinicBooking.$service.Api."; exit 1 }
    Write-Host "Saved connection string for ClinicBooking.$service.Api"
}
