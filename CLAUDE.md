# Clinic Booking

Clinic appointment booking app, close to real-world and easy to understand. Early base version that keeps growing.

## Stack
.NET 10, ASP.NET Core Web APIs, EF Core on SQL Server (LocalDB by default), Blazor Web App (Interactive Server) with MudBlazor, xUnit.

## Commands
```powershell
.\database\set-connection.ps1   # once per machine: saves the connection string in user secrets
.\database\update.ps1   # creates the database and applies migrations (start.ps1 runs it too)
.\start.ps1     # stops running apps, builds, starts the 3 APIs and the Web app
.\stop.ps1      # running apps lock files and break a build
dotnet build --nologo --verbosity quiet
dotnet test --nologo --verbosity quiet
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i database/02-seed.sql   # demo data, only when asked (04-seed-more.sql: paging set)
dotnet ef migrations add <Name> --project src/ClinicBooking.<Service>.Infrastructure --startup-project src/ClinicBooking.<Service>.Api
```
Ports (https): Web 7100, Doctors 7101, Patients 7102, Appointments 7103. The database starts empty.

## Layout
- `src/ClinicBooking.<Service>.{Api,Application,Domain,Infrastructure}` for Doctors, Patients, Appointments; `src/ClinicBooking.Web` is the UI
- `tests/ClinicBooking.<Service>.Tests`, `database/` (update, seed, reset scripts)

## Architecture rules
- One database `ClinicBooking`, one schema per service. No reading another service's tables, no foreign keys to them; call its API over HTTP.
- Services share no code projects. The Web app talks only to the APIs and has its own models.
- EF Core migrations own the schema, one set per service. A schema change means DbContext mapping, a migration, and `02-seed.sql` / `03-reset.sql` if affected. Filter and check SQL must also work on SQLite (tests).
- If a required service is down, return a clear 503 and change nothing.
- Appointments stores copies of doctor and patient names.

## Code conventions
- Layered: Api → Application → Domain; Infrastructure implements Application interfaces. Controllers call only the service; only Infrastructure uses EF or HTTP. No MediatR, no generic repository.
- API errors are `ProblemDetails` the user can read (Web shows `detail`). Web calls go through `ApiClientBase.SendAsync` and return `ApiResult`.
- Read-only queries use `AsNoTracking()`. Pass `CancellationToken` through. Get "now" from `TimeProvider`, never `DateTime.Now`.
- Lists are paged on the server: `*ListRequest` (`page` from 1, `pageSize` 1-100), returns `{items,total,page,pageSize}`. Order is chosen column, name or time, then `Id`. MudBlazor `ServerData` is 0-based. Dropdowns use `api/doctors/lookup`.
- Email is optional (NULL, never ""); the unique index covers given emails only. Specialties and qualifications are master data: used values can only be turned off.
- Change an `Appointment` only with `Version++`. `NoShow` and `Completed` are final, only from Scheduled after the start time. `CancelledBy` / `CancelReason` only on cancel (check constraint).
- Slot grid lives in `ClinicSchedule`; double booking is also blocked by filtered unique indexes. Keep both.
- UI uses MudBlazor with loading, empty and error states. Fees use `Money.Inr`.
- Do not load demo data unless asked. `DELETE api/<service>/all` stays behind `AllowDeleteAll`. Seed data: Indian names, `@dummyclinicappdemo.com` emails, never real personal data.

## Working rules
- Work in small steps. For a new feature or design change, explain the plan briefly and wait for approval before editing.
- Keep replies short. Push back honestly on a bad idea and suggest an alternative.
- Add or update tests when booking rules change (in-memory SQLite, fixed clock in `TestSupport.cs`).
- Before saying a task is done, build and run the tests, and report failures as they are.
- Ask before adding a NuGet package, running `03-reset.sql`, committing or pushing. Never commit secrets or a connection string (user secrets, or `ConnectionStrings__ClinicBooking`).

## Test cases
- Before writing test code, list the scenarios and wait for my approval. Cover positive, negative and edge cases.
- Base expected results on the requirement. If the code differs, tell me; don't change the test to match it.
- Start each test method with a short simple-English comment: Scenario (Positive / Negative / Edge), Tests (what is checked), Expected (what should happen, and why).

Details: docs/reference.md, read only when needed
