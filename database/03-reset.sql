-- Deletes all data and restarts the identity counters.
-- To get back to the starting data, run this and then 02-seed.sql.
-- Tables of the other services are added here as they are built.
USE ClinicBooking;
SET QUOTED_IDENTIFIER ON; -- required by the filtered indexes on appointments
GO

DELETE FROM appointments.Appointments;
DBCC CHECKIDENT (N'appointments.Appointments', RESEED, 0);

DELETE FROM patients.Patients;
DBCC CHECKIDENT (N'patients.Patients', RESEED, 0);

DELETE FROM doctors.Doctors;
DBCC CHECKIDENT (N'doctors.Doctors', RESEED, 0);
GO
