-- Deletes all data and restarts the identity counters.
-- To get back to the starting data, run this and then 02-seed.sql.
-- Tables of the other services are added here as they are built.
USE ClinicBooking;
SET QUOTED_IDENTIFIER ON; -- required by the filtered indexes on appointments
GO

-- A counter that was never used is left alone: reseeding it to 0 would make the first id 0 instead of 1.
DELETE FROM appointments.Appointments;
IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'appointments.Appointments') AND last_value IS NOT NULL)
    DBCC CHECKIDENT (N'appointments.Appointments', RESEED, 0);

DELETE FROM patients.Patients;
IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'patients.Patients') AND last_value IS NOT NULL)
    DBCC CHECKIDENT (N'patients.Patients', RESEED, 0);

DELETE FROM doctors.DoctorLeaves;
IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'doctors.DoctorLeaves') AND last_value IS NOT NULL)
    DBCC CHECKIDENT (N'doctors.DoctorLeaves', RESEED, 0);

DELETE FROM doctors.Doctors;
IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'doctors.Doctors') AND last_value IS NOT NULL)
    DBCC CHECKIDENT (N'doctors.Doctors', RESEED, 0);
GO
