# Stops the three APIs and the Web app started by start.ps1 (or by dotnet run).
Get-Process -Name 'ClinicBooking.*' -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "Stopping $($_.ProcessName)"
    Stop-Process -Id $_.Id -Force
}
