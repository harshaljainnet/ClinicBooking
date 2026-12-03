-- Creates the ClinicBooking database and the tables. Safe to run more than once.
-- One database, one schema per service: doctors, patients, appointments.
IF DB_ID(N'ClinicBooking') IS NULL
    CREATE DATABASE ClinicBooking;
GO

USE ClinicBooking;
SET QUOTED_IDENTIFIER ON; -- required for the filtered indexes below
GO

IF SCHEMA_ID(N'doctors') IS NULL EXEC(N'CREATE SCHEMA doctors');
GO

IF SCHEMA_ID(N'patients') IS NULL EXEC(N'CREATE SCHEMA patients');
GO

IF OBJECT_ID(N'patients.Patients', N'U') IS NULL
CREATE TABLE patients.Patients
(
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Patients PRIMARY KEY,
    FirstName     NVARCHAR(100)  NOT NULL,
    LastName      NVARCHAR(100)  NOT NULL,
    Email         NVARCHAR(200)  NOT NULL CONSTRAINT UQ_Patients_Email UNIQUE,
    Phone         NVARCHAR(30)   NULL,
    DateOfBirth   DATE           NOT NULL,
    Gender        NVARCHAR(20)   NOT NULL,
    Notes         NVARCHAR(1000) NULL
);
GO

IF SCHEMA_ID(N'appointments') IS NULL EXEC(N'CREATE SCHEMA appointments');
GO

-- DoctorId and PatientId point to other services, so they are not foreign keys.
IF OBJECT_ID(N'appointments.Appointments', N'U') IS NULL
CREATE TABLE appointments.Appointments
(
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Appointments PRIMARY KEY,
    DoctorId      INT            NOT NULL,
    PatientId     INT            NOT NULL,
    DoctorName    NVARCHAR(200)  NOT NULL,
    PatientName   NVARCHAR(200)  NOT NULL,
    StartsAt      DATETIME2(0)   NOT NULL,
    Status        NVARCHAR(20)   NOT NULL CONSTRAINT CK_Appointments_Status CHECK (Status IN (N'Scheduled', N'Completed', N'Cancelled')),
    Reason        NVARCHAR(500)  NULL
);
GO

-- A doctor or a patient can have only one active appointment per time slot, even when two bookings arrive together.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Appointments_Doctor_Slot')
    CREATE UNIQUE INDEX UX_Appointments_Doctor_Slot ON appointments.Appointments (DoctorId, StartsAt) WHERE Status <> N'Cancelled';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Appointments_Patient_Slot')
    CREATE UNIQUE INDEX UX_Appointments_Patient_Slot ON appointments.Appointments (PatientId, StartsAt) WHERE Status <> N'Cancelled';
GO

IF OBJECT_ID(N'doctors.Doctors', N'U') IS NULL
CREATE TABLE doctors.Doctors
(
    Id                  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Doctors PRIMARY KEY,
    FirstName           NVARCHAR(100)  NOT NULL,
    LastName            NVARCHAR(100)  NOT NULL,
    Specialty           NVARCHAR(100)  NOT NULL,
    Qualification       NVARCHAR(200)  NOT NULL,
    Email               NVARCHAR(200)  NOT NULL CONSTRAINT UQ_Doctors_Email UNIQUE,
    Phone               NVARCHAR(30)   NULL,
    YearsOfExperience   INT            NOT NULL,
    ConsultationFee     DECIMAL(10,2)  NOT NULL,
    IsActive            BIT            NOT NULL CONSTRAINT DF_Doctors_IsActive DEFAULT 1
);
GO

-- Databases created before the Qualification column existed get it added here.
IF COL_LENGTH(N'doctors.Doctors', N'Qualification') IS NULL
    ALTER TABLE doctors.Doctors ADD Qualification NVARCHAR(200) NOT NULL CONSTRAINT DF_Doctors_Qualification DEFAULT N'';
GO
