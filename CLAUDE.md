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

# the database starts empty; the app's "Delete all data" page (or 03-reset.sql) empties it again
# optional demo data, only when asked for:
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i database/02-seed.sql
# bigger extra set for testing paging (25 doctors, 68 patients, 110 appointments around today); only adds rows
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i database/04-seed-more.sql

# new migration for one service (run `dotnet tool restore` once first)
dotnet ef migrations add <Name> --project src/ClinicBooking.<Service>.Infrastructure --startup-project src/ClinicBooking.<Service>.Api
```
Ports (https): Web 7100, Doctors 7101, Patients 7102, Appointments 7103.

## Layout
- `src/ClinicBooking.<Service>.{Api,Application,Domain,Infrastructure}` for Doctors, Patients, Appointments
- `src/ClinicBooking.<Service>.Application`: `AppointmentService` / `DoctorService` / `PatientService` (rules and queries), DTOs, interfaces for the repository and the other services
- `src/ClinicBooking.Web`: UI (`Components/Pages`), typed API clients (`Services`), UI models (`Models`)
- `tests/ClinicBooking.Appointments.Tests`: schedule, booking, reschedule, cancel, no-show and completed rules, paging and the Home summary, plus the Web side (booking dialog, API clients, `QueryString`, page loading)
- `tests/ClinicBooking.Doctors.Tests`: doctor, leave, master data and paging rules
- `tests/ClinicBooking.Patients.Tests`: patient email, delete and paging rules
- `database/`: update (migrations), seed and reset scripts

## Architecture rules
- One database `ClinicBooking`, one schema per service. A service never reads another service's tables and has no foreign keys to them. It calls the other API over HTTP.
- Services share no code projects. The Web app talks only to the APIs and has its own models.
- EF Core migrations own the schema, one set per service. A schema change means editing the DbContext mapping, adding a migration, and updating `02-seed.sql` / `03-reset.sql` if affected. Filter and check SQL must also work on SQLite (tests).
- If a required service is down, return a clear 503 and change nothing.
- Appointments stores copies of doctor and patient names.

## Code conventions
- All three services are layered (Api → Application → Domain; Infrastructure implements the Application interfaces): controllers call only the service, and only Infrastructure uses EF or HTTP.
- No MediatR, no generic repository, no new layer without a clear need.
- API errors are `ProblemDetails` with a message a user can read: the Web app shows `detail` as is.
- Web API calls go through `ApiClientBase.SendAsync` and return `ApiResult`, so pages never crash.
- Read-only queries use `AsNoTracking()`. Pass `CancellationToken` through.
- Lists are paged on the server, never loaded whole. `GET api/<service>` takes a `*ListRequest` (`[FromQuery]`: `page` from 1, `pageSize` 1-100, filters, `sortBy`, `descending`) and returns `{items,total,page,pageSize}`. Order is the chosen column, then name or time, then `Id`, so pages are stable. The Web tables use MudBlazor `ServerData` (its page is 0-based, the API's is 1-based). Dropdowns use `api/doctors/lookup`, Home uses `api/appointments/summary`. Each service has its own copy of `Paging.cs`.
- Appointment times are local clinic time. Get "now" from the injected `TimeProvider`, not `DateTime.Now`, in booking logic.
- Email is optional for doctors and patients (stored as NULL, never ""). A unique index applies only to emails that are given.
- Specialties and qualifications are master data in Doctors (tables `Specialties`, `Qualifications`, managed on the Master data page). A doctor stores the text. Values doctors use cannot be renamed or deleted, only turned off. Delete-all keeps them.
- Doctor leave lives in Doctors; booking, reschedule and free slots ask for it, so they need that service. Adding leave never changes appointments.
- Change an `Appointment` only together with `Version++` (concurrency token).
- `NoShow` and `Completed` are final and only from Scheduled once the start time has passed, with no reason. `CancelledBy` (required) and `CancelReason` (optional) are set only on cancel; a check constraint keeps them off other statuses.
- The slot grid lives in `ClinicSchedule`. Double booking is also blocked by filtered unique indexes; keep both.
- UI uses MudBlazor components, with loading, empty and error states. Format fees with `Money.Inr` (INR).
- Do not load demo data unless asked. Delete-all endpoints (`DELETE api/<service>/all`) stay behind the `AllowDeleteAll` setting.
- Seed data uses Indian names and `@dummyclinicappdemo.com` emails. Never use real personal data.

## Working rules
- Work in small steps. For a new feature or a design change, explain the plan briefly and wait for approval before editing.
- Keep replies short. Push back honestly if a request is a bad idea, and suggest an alternative.
- Add or update tests when booking rules change. Tests use in-memory SQLite and a fixed clock (`TestSupport.cs`).
- Before saying a task is done, build and run the tests, and report failures as they are.
- Ask before adding a NuGet package, running `03-reset.sql`, committing or pushing.
- Never commit secrets or a connection string. APIs read it from user secrets (Development) or `ConnectionStrings__ClinicBooking`; keep it out of `appsettings*.json`.

## Test cases
- Before writing test code, list the scenarios and wait for my approval.
- Cover positive scenarios, negative scenarios and edge cases for the code under test.
- Base expected results on the requirement. If the code does something different, tell me; don't change the test to match it.
- Inside each test method, start with a short comment in simple English:
  - Scenario: Positive / Negative / Edge
  - Tests: what is being checked
  - Expected: what should happen, and why

## Keeping this file useful
Update it when a command, rule or structure changes. Keep it short, since it loads into every session: only add what is needed often and is not obvious from the code.
