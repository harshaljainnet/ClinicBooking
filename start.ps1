# Builds the solution, then starts the three APIs and the Web app, each in its own minimized window.
# Run from anywhere:  .\start.ps1        Stop everything with:  .\stop.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

# Apps that are still running lock their files and would break the build.
& "$root\stop.ps1"

dotnet build "$root\ClinicBooking.sln" --nologo --verbosity quiet
if ($LASTEXITCODE -ne 0) { Write-Error 'Build failed.'; exit 1 }

# Applies any new migrations. Does nothing when the database is up to date.
& "$root\database\update.ps1" -NoBuild

foreach ($project in 'Doctors.Api', 'Patients.Api', 'Appointments.Api', 'Web') {
    Start-Process dotnet -WindowStyle Minimized -ArgumentList @(
        'run', '--no-build', '--launch-profile', 'https',
        '--project', "`"$root\src\ClinicBooking.$project`"")
    Write-Host "Started ClinicBooking.$project"
}

# Wait until the Web app accepts connections, then open it.
Write-Host 'Waiting for the Web app...'
$ready = $false
foreach ($attempt in 1..60) {
    try {
        $client = [System.Net.Sockets.TcpClient]::new('localhost', 7100)
        $client.Dispose()
        $ready = $true
        break
    }
    catch { Start-Sleep -Milliseconds 500 }
}

if ($ready) { Start-Process 'https://localhost:7100' }
else { Write-Warning 'The Web app did not start within 30 seconds. Check the minimized windows for errors.' }
