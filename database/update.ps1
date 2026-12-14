# Creates the ClinicBooking database if needed and applies the EF Core migrations of the three services.
# Safe to run more than once. start.ps1 runs it; to run it yourself:  .\database\update.ps1
# Uses the same connection string as the APIs (see set-connection.ps1).
param(
    # Skip the build, when the solution has just been built.
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot

# The dotnet-ef tool is listed in the repository's tool manifest, which is found from the current folder.
Push-Location $root
try {
    dotnet tool restore | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Error 'Could not restore the dotnet-ef tool.' }

    foreach ($service in 'Doctors', 'Patients', 'Appointments') {
        $arguments = @(
            'ef', 'database', 'update',
            '--project', "src\ClinicBooking.$service.Infrastructure",
            '--startup-project', "src\ClinicBooking.$service.Api")
        if ($NoBuild) { $arguments += '--no-build' }
        # Without this, EF prints every SQL statement it runs.
        $arguments += '--', '--Logging:LogLevel:Default=Warning'

        Write-Host "Updating the $($service.ToLower()) schema"
        dotnet @arguments
        if ($LASTEXITCODE -ne 0) { Write-Error "Could not update the database for the $service service." }
    }
}
finally { Pop-Location }
