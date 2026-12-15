# Clinic Booking

Clinic appointment booking app, close to real-world and kept easy to understand.
This is an early base version that will keep growing.

## Stack
.NET 10, ASP.NET Core Web APIs, EF Core on SQL Server (LocalDB by default), Blazor Web App (Interactive Server) with MudBlazor, xUnit.

## Commands
```powershell
.\database\set-connection.ps1   # once per machine: saves the connection string in user secrets (LocalDB unless -ConnectionString)
.\database\update.ps1   # creates the database and applies migrations (start.ps1 runs it too)
.\start.ps1     # stops running apps, builds, starts the 3 APIs and the Web app
.\stop.ps1      # stops them (running apps lock files and break a build)
dotnet build --nologo --verbosity quiet
dotnet test --nologo --verbosity quiet

# seed an empty database; use 03-reset.sql + 02-seed.sql to reset (deletes all data)
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i database/02-seed.sql

# new migration for one service (run `dotnet tool restore` once first)
dotnet ef migrations add <Name> --project src/ClinicBooking.<Service>.Infrastructure --startup-project src/ClinicBooking.<Service>.Api
```
Ports (https): Web 7100, Doctors 7101, Patients 7102, Appointments 7103.

## Layout
- `src/ClinicBooking.<Service>.{Api,Domain,Infrastructure}` for Doctors, Patients, Appointments
- `src/ClinicBooking.Appointments.Application`: `AppointmentService` (rules and queries), DTOs, interfaces for the repository and the other services
- `src/ClinicBooking.Web`: UI (`Components/Pages`), typed API clients (`Services`), UI models (`Models`)
- `tests/ClinicBooking.Appointments.Tests`: schedule and booking rules, plus the Web booking dialog's error message
- `database/`: update (migrations), seed and reset scripts

## Architecture rules
- One database `ClinicBooking`, one schema per service. A service never reads another service's tables and has no foreign keys to them. It calls the other API over HTTP.
- Services share no code projects. The Web app talks only to the APIs and has its own models.
- EF Core migrations own the schema, one set per service. A schema change means editing the DbContext mapping, adding a migration, and updating `02-seed.sql` / `03-reset.sql` if affected. Filter and check SQL must also work on SQLite (tests).
- If a required service is down, return a clear 503 and change nothing.
- Appointments stores copies of doctor and patient names.

## Code conventions
- Appointments is layered (Api → Application → Domain; Infrastructure implements the Application interfaces): controllers call only `AppointmentService`, and only Infrastructure uses EF or HTTP.
- Doctors and Patients are not layered: controllers use the DbContext directly. Doctors gets the same layering in a later phase; Patients stays as it is.
- No MediatR, no generic repository, no new layer without a clear need.
- API errors are `ProblemDetails` with a message a user can read: the Web app shows `detail` as is.
- Web API calls go through `ApiClientBase.SendAsync` and return `ApiResult`, so pages never crash.
- Read-only queries use `AsNoTracking()`. Pass `CancellationToken` through.
- Appointment times are local clinic time. Get "now" from the injected `TimeProvider`, not `DateTime.Now`, in booking logic.
- The slot grid lives in `ClinicSchedule`. Double booking is also blocked by filtered unique indexes; keep both.
- UI uses MudBlazor components, with loading, empty and error states. Format fees with `Money.Inr` (INR).
- Seed data uses Indian names and `@dummyclinicappdemo.com` emails. Never use real personal data.

## Working rules
- Work in small steps. For a new feature or a design change, explain the plan briefly and wait for approval before editing.
- Keep replies short. Push back honestly if a request is a bad idea, and suggest an alternative.
- Add or update tests when booking rules change. Tests use in-memory SQLite and a fixed clock (`TestSupport.cs`).
- Before saying a task is done, build and run the tests, and report failures as they are.
- Ask before adding a NuGet package, running `03-reset.sql`, committing or pushing.
- Never commit secrets or a connection string. APIs read it from user secrets (Development) or `ConnectionStrings__ClinicBooking`; keep it out of `appsettings*.json`.

## Keeping this file useful
Update it when a command, rule or structure changes. Keep it short, since it loads into every session: only add what is needed often and is not obvious from the code.
