-- Adds starting data. Does nothing for a table that already has rows.
-- Consultation fees are in Indian rupees (INR).
USE ClinicBooking;
SET QUOTED_IDENTIFIER ON; -- required by the filtered indexes on appointments
GO

IF NOT EXISTS (SELECT 1 FROM doctors.Doctors)
INSERT INTO doctors.Doctors (FirstName, LastName, Specialty, Qualification, Email, Phone, YearsOfExperience, ConsultationFee, IsActive)
VALUES
    (N'Ananya', N'Iyer', N'General Practice', N'MBBS, MD (Family Medicine)', N'ananya.iyer@dummyclinicappdemo.com', N'555-0101', 12, 600.00, 1),
    (N'Rajesh', N'Kulkarni', N'Cardiology', N'MBBS, MD, DM (Cardiology)', N'rajesh.kulkarni@dummyclinicappdemo.com', N'555-0102', 18, 1500.00, 1),
    (N'Priya', N'Sharma', N'Dermatology', N'MBBS, MD (Dermatology)', N'priya.sharma@dummyclinicappdemo.com', N'555-0103', 9, 1000.00, 1),
    (N'Arjun', N'Mehta', N'Pediatrics', N'MBBS, MD (Pediatrics)', N'arjun.mehta@dummyclinicappdemo.com', N'555-0104', 14, 800.00, 1),
    (N'Kavita', N'Reddy', N'Orthopedics', N'MBBS, MS (Orthopedics)', N'kavita.reddy@dummyclinicappdemo.com', N'555-0105', 11, 1200.00, 1),
    (N'Sanjay', N'Gupta', N'Neurology', N'MBBS, MD, DM (Neurology)', N'sanjay.gupta@dummyclinicappdemo.com', N'555-0106', 20, 1800.00, 1),
    (N'Meera', N'Nair', N'Gynecology', N'MBBS, MS (Obstetrics and Gynaecology)', N'meera.nair@dummyclinicappdemo.com', N'555-0107', 7, 1100.00, 1),
    (N'Suresh', N'Patil', N'General Practice', N'MBBS', N'suresh.patil@dummyclinicappdemo.com', N'555-0108', 5, 500.00, 0);
GO

IF NOT EXISTS (SELECT 1 FROM patients.Patients)
INSERT INTO patients.Patients (FirstName, LastName, Email, Phone, DateOfBirth, Gender, Notes)
VALUES
    (N'Diya', N'Malhotra', N'diya.malhotra@dummyclinicappdemo.com', N'555-0201', '1988-03-14', N'Female', N'Allergic to penicillin.'),
    (N'Rohan', N'Verma', N'rohan.verma@dummyclinicappdemo.com', N'555-0202', '1975-11-02', N'Male',   NULL),
    (N'Ishita', N'Banerjee', N'ishita.banerjee@dummyclinicappdemo.com', N'555-0203', '1995-07-21', N'Female', NULL),
    (N'Kabir', N'Patel', N'kabir.patel@dummyclinicappdemo.com', N'555-0204', '2016-01-09', N'Male',   N'Child patient. Parent: Neha Patel.'),
    (N'Sunita', N'Deshmukh', N'sunita.deshmukh@dummyclinicappdemo.com', N'555-0205', '1962-09-30', N'Female', N'Type 2 diabetes, under review.'),
    (N'Karthik', N'Subramanian', N'karthik.subramanian@dummyclinicappdemo.com', NULL,        '1990-05-18', N'Male',   NULL),
    (N'Pooja', N'Joshi', N'pooja.joshi@dummyclinicappdemo.com', N'555-0207', '2001-12-05', N'Female', NULL),
    (N'Amit', N'Chaudhary', N'amit.chaudhary@dummyclinicappdemo.com', N'555-0208', '1983-02-27', N'Male',   N'Prefers morning appointments.'),
    (N'Lakshmi', N'Menon', N'lakshmi.menon@dummyclinicappdemo.com', N'555-0209', '1970-08-11', N'Female', NULL),
    (N'Kiran', N'Bhatia', N'kiran.bhatia@dummyclinicappdemo.com', N'555-0210', '1998-04-03', N'Other',  NULL);
GO

-- Appointments are placed relative to today (next working days), so the data always looks current.
IF NOT EXISTS (SELECT 1 FROM appointments.Appointments)
BEGIN
    -- 1900-01-01 was a Monday, so the day number modulo 7 is 0 for Monday ... 5 for Saturday, 6 for Sunday.
    DECLARE @prev DATETIME2(0) = DATEADD(DAY, -1, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0)));
    WHILE DATEDIFF(DAY, '19000101', @prev) % 7 >= 5 SET @prev = DATEADD(DAY, -1, @prev);

    DECLARE @d1 DATETIME2(0) = DATEADD(DAY, 1, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0)));
    WHILE DATEDIFF(DAY, '19000101', @d1) % 7 >= 5 SET @d1 = DATEADD(DAY, 1, @d1);

    DECLARE @d2 DATETIME2(0) = DATEADD(DAY, 1, @d1);
    WHILE DATEDIFF(DAY, '19000101', @d2) % 7 >= 5 SET @d2 = DATEADD(DAY, 1, @d2);

    DECLARE @d3 DATETIME2(0) = DATEADD(DAY, 1, @d2);
    WHILE DATEDIFF(DAY, '19000101', @d3) % 7 >= 5 SET @d3 = DATEADD(DAY, 1, @d3);

    INSERT INTO appointments.Appointments (DoctorId, PatientId, DoctorName, PatientName, StartsAt, Status, Reason, CancelledBy, CancelReason)
    SELECT d.Id, p.Id, d.FirstName + N' ' + d.LastName, p.FirstName + N' ' + p.LastName,
           DATEADD(MINUTE, v.MinutesFromMidnight, v.Day), v.Status, v.Reason, v.CancelledBy, v.CancelReason
    FROM (VALUES
        (N'ananya.iyer@dummyclinicappdemo.com',  N'diya.malhotra@dummyclinicappdemo.com', @prev, 570, N'Completed', N'Annual check-up', NULL, NULL),
        (N'rajesh.kulkarni@dummyclinicappdemo.com',    N'sunita.deshmukh@dummyclinicappdemo.com',   @prev, 600, N'Completed', N'Blood pressure follow-up', NULL, NULL),
        (N'arjun.mehta@dummyclinicappdemo.com',   N'kabir.patel@dummyclinicappdemo.com',     @prev, 630, N'NoShow', N'Ear pain', NULL, NULL),
        (N'ananya.iyer@dummyclinicappdemo.com',  N'rohan.verma@dummyclinicappdemo.com',    @d1,   540, N'Scheduled', N'Persistent cough', NULL, NULL),
        (N'rajesh.kulkarni@dummyclinicappdemo.com',    N'sunita.deshmukh@dummyclinicappdemo.com',   @d1,   600, N'Scheduled', N'Heart palpitations', NULL, NULL),
        (N'arjun.mehta@dummyclinicappdemo.com',   N'kabir.patel@dummyclinicappdemo.com',     @d1,   660, N'Scheduled', N'Vaccination', NULL, NULL),
        (N'priya.sharma@dummyclinicappdemo.com',    N'ishita.banerjee@dummyclinicappdemo.com',        @d2,   570, N'Scheduled', N'Skin rash', NULL, NULL),
        (N'kavita.reddy@dummyclinicappdemo.com',    N'amit.chaudhary@dummyclinicappdemo.com', @d2,   840, N'Scheduled', N'Knee pain', NULL, NULL),
        (N'ananya.iyer@dummyclinicappdemo.com',  N'pooja.joshi@dummyclinicappdemo.com',      @d3,   630, N'Cancelled', N'Flu symptoms', N'Patient', N'Feeling better, no need to visit')
    ) AS v (DoctorEmail, PatientEmail, Day, MinutesFromMidnight, Status, Reason, CancelledBy, CancelReason)
    JOIN doctors.Doctors d ON d.Email = v.DoctorEmail
    JOIN patients.Patients p ON p.Email = v.PatientEmail;

    -- Two late-afternoon appointments today, so the home page has something to show (working days only).
    DECLARE @today DATETIME2(0) = CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0));
    IF DATEDIFF(DAY, '19000101', @today) % 7 < 5
    INSERT INTO appointments.Appointments (DoctorId, PatientId, DoctorName, PatientName, StartsAt, Status, Reason)
    SELECT d.Id, p.Id, d.FirstName + N' ' + d.LastName, p.FirstName + N' ' + p.LastName,
           DATEADD(MINUTE, v.MinutesFromMidnight, @today), N'Scheduled', v.Reason
    FROM (VALUES
        (N'arjun.mehta@dummyclinicappdemo.com', N'lakshmi.menon@dummyclinicappdemo.com', 960, N'Fever and sore throat'),
        (N'sanjay.gupta@dummyclinicappdemo.com', N'pooja.joshi@dummyclinicappdemo.com',  990, N'Recurring headaches')
    ) AS v (DoctorEmail, PatientEmail, MinutesFromMidnight, Reason)
    JOIN doctors.Doctors d ON d.Email = v.DoctorEmail
    JOIN patients.Patients p ON p.Email = v.PatientEmail;
END
GO
