# Clinic Booking

Clinic appointment booking app: .NET 10, ASP.NET Core APIs, EF Core on SQL Server, Blazor with MudBlazor.

## Run it

First time on a machine, in this order:

```powershell
# 1. save the connection string in user secrets
.\database\set-connection.ps1

# 2. create the database and tables (EF Core migrations)
.\database\update.ps1

# 3. add the starting data
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i database/02-seed.sql

# 4. build and start the APIs and the Web app
.\start.ps1
```

After that, `.\start.ps1` is enough: it applies any new migrations before starting.

The Web app runs at https://localhost:7100. Stop everything with `.\stop.ps1`.

For another SQL Server, pass `-ConnectionString` to `set-connection.ps1` and change `-S` in the `sqlcmd` line.

### Database created before migrations
A `ClinicBooking` database made by the old `01-create.sql` cannot be upgraded. Drop it (this deletes its data), then run steps 2 and 3:

```powershell
.\stop.ps1
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -Q "DROP DATABASE ClinicBooking"
```

### Changing the schema
Change the entity or DbContext mapping, then add a migration for that service (here Appointments):

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/ClinicBooking.Appointments.Infrastructure --startup-project src/ClinicBooking.Appointments.Api
.\database\update.ps1
```
