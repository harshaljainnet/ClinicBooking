# Clinic Booking

Clinic appointment booking app: .NET 10, ASP.NET Core APIs, EF Core on SQL Server, Blazor with MudBlazor.

## Run it

```powershell
# create and seed the database (first time only)
sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i database/01-create.sql -i database/02-seed.sql

# save the connection string in user secrets (once per machine, before start.ps1)
.\database\set-connection.ps1

# build and start the APIs and the Web app
.\start.ps1
```

The Web app runs at https://localhost:7100. Stop everything with `.\stop.ps1`.

For another SQL Server, pass `-ConnectionString` to `set-connection.ps1` and change `-S` in the `sqlcmd` line.
