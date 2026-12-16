-- More demo data for testing paging and filters: 25 doctors, 68 patients and 110 appointments.
-- Only adds rows. It never deletes or changes anything, and skips a doctor or patient that already exists
-- (same name or same email). Doctors use the specialties and qualifications of the master data.
-- Appointments are placed on working days around today: 50 in the past (many still 'Scheduled', so they can be
-- marked completed or no-show), 9 today, 51 in the future. Run on a weekend, nothing is added for "today".
-- Run it again on the same day and no appointment is added twice; on another day it adds a new set.
-- Everything is made up: dummy emails, 555 phone numbers.
USE ClinicBooking;
SET QUOTED_IDENTIFIER ON; -- required by the filtered indexes on appointments
SET XACT_ABORT ON;        -- any error undoes the whole script
GO

BEGIN TRANSACTION;

INSERT INTO doctors.Doctors (FirstName, LastName, Specialty, Qualification, Email, Phone, YearsOfExperience, ConsultationFee, IsActive)
SELECT v.FirstName, v.LastName, v.Specialty, v.Qualification, v.Email, v.Phone, v.YearsOfExperience, v.ConsultationFee, v.IsActive
FROM (VALUES
    (N'Vandana', N'Kapoor', N'General Practice', N'MBBS, MD (Family Medicine)', N'vandana.kapoor@dummyclinicappdemo.com', N'555-0301', 14, 700.00, 1),
    (N'Harish', N'Venkataraman', N'General Practice', N'MBBS, MD (Medicine)', N'harish.venkataraman@dummyclinicappdemo.com', N'555-0302', 22, 900.00, 1),
    (N'Neelam', N'Saxena', N'General Practice', N'MBBS', NULL, N'555-0303', 6, 500.00, 1),
    (N'Prakash', N'Rao', N'General Practice', N'MBBS', N'prakash.rao@dummyclinicappdemo.com', N'555-0304', 31, 600.00, 0),
    (N'Aditya', N'Menon', N'Cardiology', N'MBBS, MD, DM (Cardiology)', N'aditya.menon@dummyclinicappdemo.com', N'555-0305', 16, 1600.00, 1),
    (N'Shalini', N'Bhattacharya', N'Cardiology', N'MBBS, MD, DM (Cardiology)', N'shalini.bhattacharya@dummyclinicappdemo.com', N'555-0306', 19, 1800.00, 1),
    (N'Tanvi', N'Deshpande', N'Dermatology', N'MBBS, MD (Dermatology)', N'tanvi.deshpande@dummyclinicappdemo.com', N'555-0307', 8, 1100.00, 1),
    (N'Farhan', N'Qureshi', N'Dermatology', N'MBBS, MD (Dermatology)', N'farhan.qureshi@dummyclinicappdemo.com', NULL, 12, 1200.00, 0),
    (N'Rohini', N'Kulshreshtha', N'Pediatrics', N'MBBS, MD (Pediatrics)', N'rohini.kulshreshtha@dummyclinicappdemo.com', N'555-0308', 10, 850.00, 1),
    (N'Manish', N'Agarwal', N'Pediatrics', N'MBBS, MD, DM (Paediatrics)', N'manish.agarwal@dummyclinicappdemo.com', N'555-0309', 24, 1400.00, 1),
    (N'Gurpreet', N'Bedi', N'Orthopedics', N'MBBS, MS (Orthopedics)', N'gurpreet.bedi@dummyclinicappdemo.com', N'555-0310', 17, 1300.00, 1),
    (N'Deepa', N'Krishnan', N'Orthopedics', N'MBBS, MS (Orthopedics)', N'deepa.krishnan@dummyclinicappdemo.com', N'555-0311', 9, 1100.00, 1),
    (N'Nikhil', N'Joshi', N'Neurology', N'MBBS, MD, DM (Neurology)', N'nikhil.joshi@dummyclinicappdemo.com', N'555-0312', 13, 1700.00, 1),
    (N'Sunanda', N'Mukherjee', N'Neurology', N'MBBS, MD, DM (Neurology)', N'sunanda.mukherjee@dummyclinicappdemo.com', N'555-0313', 21, 2200.00, 1),
    (N'Aarti', N'Chopra', N'Gynecology', N'MBBS, MS (Obstetrics and Gynaecology)', N'aarti.chopra@dummyclinicappdemo.com', N'555-0314', 15, 1300.00, 1),
    (N'Fatima', N'Sheikh', N'Gynecology', N'MBBS, MS (Obstetrics and Gynaecology)', N'fatima.sheikh@dummyclinicappdemo.com', N'555-0315', 8, 1000.00, 1),
    (N'Vivek', N'Naidu', N'ENT', N'MBBS, MS (ENT)', N'vivek.naidu@dummyclinicappdemo.com', N'555-0316', 11, 900.00, 1),
    (N'Pallavi', N'Hegde', N'ENT', N'MBBS, MS (ENT)', N'pallavi.hegde@dummyclinicappdemo.com', N'555-0317', 5, 800.00, 1),
    (N'Rakesh', N'Tiwari', N'Ophthalmology', N'MBBS, MS (Ophthalmology)', N'rakesh.tiwari@dummyclinicappdemo.com', N'555-0318', 18, 1000.00, 1),
    (N'Leena', N'Thomas', N'Psychiatry', N'MBBS, MD (Psychiatry)', N'leena.thomas@dummyclinicappdemo.com', N'555-0319', 12, 1500.00, 1),
    (N'Jayesh', N'Parekh', N'Dentistry', N'BDS, MDS', N'jayesh.parekh@dummyclinicappdemo.com', N'555-0320', 10, 700.00, 1),
    (N'Smita', N'Kamat', N'Dentistry', N'BDS', NULL, NULL, 4, 500.00, 1),
    (N'Arvind', N'Pillai', N'Physiotherapy', N'BPT, MPT', N'arvind.pillai@dummyclinicappdemo.com', N'555-0321', 9, 600.00, 1),
    (N'Rekha', N'Srinivasan', N'Haematology', N'MBBS, MD (Medicine)', N'rekha.srinivasan@dummyclinicappdemo.com', N'555-0322', 20, 2000.00, 1),
    (N'Mohan', N'Ramaswamy', N'Nephrology', N'MBBS, MD, DM (Nephrology)', N'mohan.ramaswamy@dummyclinicappdemo.com', N'555-0323', 25, 2500.00, 1)
) AS v (FirstName, LastName, Specialty, Qualification, Email, Phone, YearsOfExperience, ConsultationFee, IsActive)
WHERE NOT EXISTS (SELECT 1 FROM doctors.Doctors d
                  WHERE (d.FirstName = v.FirstName AND d.LastName = v.LastName) OR d.Email = v.Email);
PRINT CONCAT(N'Doctors added: ', @@ROWCOUNT);

INSERT INTO patients.Patients (FirstName, LastName, Email, Phone, DateOfBirth, Gender, Notes)
SELECT v.FirstName, v.LastName, v.Email, v.Phone, v.DateOfBirth, v.Gender, v.Notes
FROM (VALUES
    (N'Vikram', N'Chauhan', N'vikram.chauhan@dummyclinicappdemo.com', N'555-0401', '1979-04-10', N'Male', N'Hypertension since 2016, on amlodipine 5 mg. Type 2 diabetes, last HbA1c 7.8%.'),
    (N'Sandeep', N'Bhandari', N'sandeep.bhandari@dummyclinicappdemo.com', N'555-0402', '1990-10-22', N'Male', NULL),
    (N'Manoj', N'Tripathi', N'manoj.tripathi@dummyclinicappdemo.com', N'555-0403', '1966-10-22', N'Male', N'Coronary artery disease, stent placed in 2021. Hypertension. Takes aspirin and atorvastatin daily.'),
    (N'Dinesh', N'Oswal', N'dinesh.oswal@dummyclinicappdemo.com', N'555-0404', '1984-10-06', N'Male', NULL),
    (N'Yash', N'Thakkar', N'yash.thakkar@dummyclinicappdemo.com', N'555-0405', '2001-05-24', N'Male', NULL),
    (N'Ramesh', N'Naik', NULL, N'555-0406', '1963-09-01', N'Male', N'Type 2 diabetes and osteoarthritis of both knees. Prefers morning appointments.'),
    (N'Abhishek', N'Dubey', N'abhishek.dubey@dummyclinicappdemo.com', N'555-0407', '1995-01-11', N'Male', NULL),
    (N'Tarun', N'Sethi', N'tarun.sethi@dummyclinicappdemo.com', N'555-0408', '1993-12-06', N'Male', N'Anxiety and low mood, attends counselling. Not on medication at present.'),
    (N'Gopal', N'Krishnamurthy', N'gopal.krishnamurthy@dummyclinicappdemo.com', N'555-0409', '1958-12-15', N'Male', N'Type 2 diabetes for 15 years, hypertension and chronic kidney disease stage 3. Avoid NSAID painkillers.'),
    (N'Imran', N'Ansari', N'imran.ansari@dummyclinicappdemo.com', N'555-0410', '1985-10-04', N'Male', N'Bronchial asthma since childhood, carries a rescue inhaler. Allergic to dust.'),
    (N'Pranav', N'Kale', N'pranav.kale@dummyclinicappdemo.com', N'555-0411', '1998-04-22', N'Male', NULL),
    (N'Santosh', N'Shetty', N'santosh.shetty@dummyclinicappdemo.com', N'555-0412', '1972-08-25', N'Male', N'High cholesterol and obesity (BMI 33). Advised diet control and regular walking.'),
    (N'Deepak', N'Rawat', N'deepak.rawat@dummyclinicappdemo.com', N'555-0413', '1990-03-20', N'Male', N'Epilepsy, on levetiracetam. Last seizure about two years ago.'),
    (N'Naveen', N'Gowda', N'naveen.gowda@dummyclinicappdemo.com', N'555-0414', '1987-09-22', N'Male', NULL),
    (N'Ajay', N'Mishra', N'ajay.mishra@dummyclinicappdemo.com', N'555-0415', '1976-08-04', N'Male', NULL),
    (N'Sumit', N'Ghosh', N'sumit.ghosh@dummyclinicappdemo.com', N'555-0416', '1982-02-05', N'Male', NULL),
    (N'Varun', N'Bajaj', N'varun.bajaj@dummyclinicappdemo.com', N'555-0417', '1996-01-20', N'Male', NULL),
    (N'Ashok', N'Pawar', NULL, N'555-0418', '1955-09-10', N'Male', N'COPD, ex-smoker (30 pack-years). Uses a salbutamol inhaler.'),
    (N'Lokesh', N'Yadav', N'lokesh.yadav@dummyclinicappdemo.com', N'555-0419', '1980-03-14', N'Male', NULL),
    (N'Mohit', N'Arora', N'mohit.arora@dummyclinicappdemo.com', N'555-0420', '1992-05-01', N'Male', NULL),
    (N'Jaspreet', N'Gill', N'jaspreet.gill@dummyclinicappdemo.com', N'555-0421', '1974-08-20', N'Male', N'Hypertension, on telmisartan 40 mg.'),
    (N'Siddharth', N'Rane', N'siddharth.rane@dummyclinicappdemo.com', N'555-0422', '1989-05-05', N'Male', NULL),
    (N'Chetan', N'Salunkhe', N'chetan.salunkhe@dummyclinicappdemo.com', N'555-0423', '1969-07-21', N'Male', NULL),
    (N'Yusuf', N'Khan', N'yusuf.khan@dummyclinicappdemo.com', N'555-0424', '1980-11-01', N'Male', N'Allergic to sulfa drugs.'),
    (N'Omkar', N'Jadhav', N'omkar.jadhav@dummyclinicappdemo.com', N'555-0425', '2003-08-19', N'Male', NULL),
    (N'Pradeep', N'Nambiar', NULL, N'555-0426', '1949-02-04', N'Male', N'Hypertension, type 2 diabetes and a heart attack in 2018. Needs regular follow-up.'),
    (N'Tushar', N'Wagh', N'tushar.wagh@dummyclinicappdemo.com', N'555-0427', '1978-04-27', N'Male', NULL),
    (N'Ritesh', N'Agrawal', N'ritesh.agrawal@dummyclinicappdemo.com', N'555-0428', '1987-06-15', N'Male', N'Migraine with aura, about 3 attacks a month.'),
    (N'Aryan', N'Mahajan', N'aryan.mahajan@dummyclinicappdemo.com', N'555-0429', '2017-02-28', N'Male', N'Mild asthma. Parent: Sunil Mahajan.'),
    (N'Advait', N'Kelkar', NULL, N'555-0430', '2020-07-09', N'Male', N'Peanut allergy. Parent: Mrunal Kelkar.'),
    (N'Rudra', N'Pillai', N'rudra.pillai@dummyclinicappdemo.com', N'555-0431', '2013-08-25', N'Male', N'Parent: Anil Pillai.'),
    (N'Ishaan', N'Bhagat', NULL, NULL, '2018-08-24', N'Male', NULL),
    (N'Anjali', N'Desai', N'anjali.desai@dummyclinicappdemo.com', N'555-0432', '1991-05-09', N'Female', N'PCOS, irregular cycles. Trying to lose weight.'),
    (N'Meenakshi', N'Sundaram', N'meenakshi.sundaram@dummyclinicappdemo.com', N'555-0433', '1960-08-24', N'Female', N'Type 2 diabetes, hypertension and knee osteoarthritis. Uses a walking stick.'),
    (N'Sneha', N'Kulkarni', N'sneha.kulkarni@dummyclinicappdemo.com', N'555-0434', '1994-10-14', N'Female', N'Pregnant, 28 weeks, first pregnancy. Mild anaemia, on iron and folic acid.'),
    (N'Nandini', N'Rao', N'nandini.rao@dummyclinicappdemo.com', N'555-0435', '1975-08-10', N'Female', N'Hypothyroidism, on thyroxine 75 mcg.'),
    (N'Ritu', N'Singhal', N'ritu.singhal@dummyclinicappdemo.com', N'555-0436', '1983-06-27', N'Female', NULL),
    (N'Farida', N'Shaikh', N'farida.shaikh@dummyclinicappdemo.com', N'555-0437', '1968-03-04', N'Female', N'Hypertension and type 2 diabetes, both controlled with tablets.'),
    (N'Kavya', N'Shenoy', N'kavya.shenoy@dummyclinicappdemo.com', N'555-0438', '2000-10-18', N'Female', NULL),
    (N'Sakshi', N'Bansal', N'sakshi.bansal@dummyclinicappdemo.com', N'555-0439', '1997-01-07', N'Female', NULL),
    (N'Revathi', N'Narayanan', NULL, N'555-0440', '1952-04-23', N'Female', N'Osteoarthritis of the knees, osteoporosis and hypertension. Fall risk, needs help when walking.'),
    (N'Mamta', N'Sinha', N'mamta.sinha@dummyclinicappdemo.com', N'555-0441', '1970-05-23', N'Female', NULL),
    (N'Gayatri', N'Phadke', N'gayatri.phadke@dummyclinicappdemo.com', N'555-0442', '1985-07-08', N'Female', NULL),
    (N'Harleen', N'Kaur', N'harleen.kaur@dummyclinicappdemo.com', N'555-0443', '1998-12-22', N'Female', N'Low haemoglobin, on iron supplements.'),
    (N'Swati', N'Mohite', N'swati.mohite@dummyclinicappdemo.com', N'555-0444', '1988-06-06', N'Female', NULL),
    (N'Bhavna', N'Trivedi', N'bhavna.trivedi@dummyclinicappdemo.com', N'555-0445', '1978-02-08', N'Female', NULL),
    (N'Zoya', N'Merchant', N'zoya.merchant@dummyclinicappdemo.com', N'555-0446', '1989-07-05', N'Female', N'Asthma and dust allergy. Uses a preventer inhaler daily.'),
    (N'Rukmini', N'Das', NULL, N'555-0447', '1957-10-11', N'Female', N'Type 2 diabetes with early kidney disease. Creatinine to be checked every 3 months.'),
    (N'Tara', N'Fernandes', N'tara.fernandes@dummyclinicappdemo.com', N'555-0448', '1986-11-18', N'Female', N'Allergic to penicillin.'),
    (N'Anushka', N'Saxena', N'anushka.saxena@dummyclinicappdemo.com', N'555-0449', '2002-07-07', N'Female', NULL),
    (N'Charu', N'Goyal', N'charu.goyal@dummyclinicappdemo.com', N'555-0450', '1993-10-18', N'Female', NULL),
    (N'Lata', N'Gaikwad', N'lata.gaikwad@dummyclinicappdemo.com', N'555-0451', '1962-05-18', N'Female', N'Hypertension for 10 years. Prefers a lady doctor.'),
    (N'Sheetal', N'Parmar', N'sheetal.parmar@dummyclinicappdemo.com', N'555-0452', '1981-09-13', N'Female', NULL),
    (N'Usha', N'Venkatesh', NULL, N'555-0453', '1948-12-09', N'Female', N'Hypertension, coronary artery disease and knee arthritis. Comes with her son.'),
    (N'Manisha', N'Thorat', N'manisha.thorat@dummyclinicappdemo.com', N'555-0454', '1991-06-28', N'Female', NULL),
    (N'Divya', N'Menon', N'divya.menon@dummyclinicappdemo.com', N'555-0455', '1999-08-08', N'Female', NULL),
    (N'Poornima', N'Hiremath', N'poornima.hiremath@dummyclinicappdemo.com', N'555-0456', '1973-03-17', N'Female', N'Hypothyroidism and high cholesterol. Both on regular medicines.'),
    (N'Shabana', N'Pathan', N'shabana.pathan@dummyclinicappdemo.com', N'555-0457', '1979-05-02', N'Female', N'Depression, on sertraline 50 mg. Follow-up every two months.'),
    (N'Komal', N'Jagtap', N'komal.jagtap@dummyclinicappdemo.com', N'555-0458', '1996-12-20', N'Female', NULL),
    (N'Nisha', N'Chandra', N'nisha.chandra@dummyclinicappdemo.com', N'555-0459', '1984-04-10', N'Female', NULL),
    (N'Rina', N'Bose', N'rina.bose@dummyclinicappdemo.com', N'555-0460', '1967-03-28', N'Female', NULL),
    (N'Aishwarya', N'Nair', N'aishwarya.nair@dummyclinicappdemo.com', N'555-0461', '1995-07-22', N'Female', NULL),
    (N'Maya', N'Kamble', N'maya.kamble@dummyclinicappdemo.com', N'555-0462', '1977-10-05', N'Female', NULL),
    (N'Sarita', N'Joshi', N'sarita.joshi@dummyclinicappdemo.com', N'555-0463', '1964-08-13', N'Female', NULL),
    (N'Aarohi', N'Deshmukh', NULL, NULL, '2021-11-16', N'Female', N'Parent: Vaishali Deshmukh.'),
    (N'Myra', N'Kapoor', N'myra.kapoor@dummyclinicappdemo.com', N'555-0464', '2019-11-02', N'Female', N'Recurrent tonsillitis. Parent: Rohit Kapoor.'),
    (N'Anaya', N'Shah', N'anaya.shah@dummyclinicappdemo.com', N'555-0465', '2015-10-10', N'Female', NULL),
    (N'Sasha', N'Mehra', N'sasha.mehra@dummyclinicappdemo.com', N'555-0466', '1999-12-02', N'Other', NULL)
) AS v (FirstName, LastName, Email, Phone, DateOfBirth, Gender, Notes)
WHERE NOT EXISTS (SELECT 1 FROM patients.Patients p
                  WHERE (p.FirstName = v.FirstName AND p.LastName = v.LastName) OR p.Email = v.Email);
PRINT CONCAT(N'Patients added: ', @@ROWCOUNT);

-- Working days around today: 0 is today, 1 the next working day, -1 the previous one, and so on.
-- 1900-01-01 was a Monday, so the day number modulo 7 is 0 for Monday ... 4 for Friday.
DECLARE @today DATE = CAST(GETDATE() AS DATE);
DECLARE @days TABLE (WorkDay INT PRIMARY KEY, Day DATETIME2(0) NOT NULL);
WITH n AS (
    SELECT TOP (181) DATEADD(DAY, ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 91, @today) AS D FROM sys.all_columns
), w AS (
    SELECT D, SIGN(DATEDIFF(DAY, @today, D)) AS Side FROM n WHERE DATEDIFF(DAY, '19000101', D) % 7 < 5
)
INSERT INTO @days (WorkDay, Day)
SELECT CASE Side WHEN 0 THEN 0
                 WHEN 1 THEN ROW_NUMBER() OVER (PARTITION BY Side ORDER BY D)
                 ELSE -ROW_NUMBER() OVER (PARTITION BY Side ORDER BY D DESC) END,
       D
FROM w;

INSERT INTO appointments.Appointments (DoctorId, PatientId, DoctorName, PatientName, StartsAt, Status, Reason, CancelledBy, CancelReason)
SELECT d.Id, p.Id, d.FirstName + N' ' + d.LastName, p.FirstName + N' ' + p.LastName,
       DATEADD(MINUTE, v.MinutesFromMidnight, dy.Day), v.Status, v.Reason, v.CancelledBy, v.CancelReason
FROM (VALUES
    (N'Prakash Rao', N'Jaspreet Gill', -20, 690, N'Completed', N'Home BP readings around 160/100 for 5 days with a morning headache.', NULL, NULL),
    (N'Prakash Rao', N'Farida Shaikh', -20, 840, N'Cancelled', N'Tingling and numbness in both feet. Diabetes review.', N'Patient', N'Family emergency.'),
    (N'Farhan Qureshi', N'Gopal Krishnamurthy', -19, 720, N'Completed', N'Dry, itchy skin and a slow-healing sore on the leg.', NULL, NULL),
    (N'Aditya Menon', N'Sandeep Bhandari', -19, 840, N'NoShow', N'Palpitations and a racing heartbeat, mostly in the evenings.', NULL, NULL),
    (N'Sunanda Mukherjee', N'Farida Shaikh', -19, 900, N'NoShow', N'Burning pain in both feet at night. Diabetic neuropathy suspected.', NULL, NULL),
    (N'Arvind Pillai', N'Poornima Hiremath', -18, 780, N'Completed', N'Sprained ankle two weeks ago, still swollen when walking.', NULL, NULL),
    (N'Arvind Pillai', N'Meenakshi Sundaram', -17, 600, N'NoShow', N'Knee osteoarthritis. Strengthening exercises advised by the orthopedic doctor.', NULL, NULL),
    (N'Aditya Menon', N'Jaspreet Gill', -17, 630, N'Cancelled', N'Pounding heartbeat and BP readings above 150/95 for a week.', N'Patient', N'Feeling better, no need to visit.'),
    (N'Mohan Ramaswamy', N'Usha Venkatesh', -17, 660, N'NoShow', N'High BP with foamy urine.', NULL, NULL),
    (N'Vandana Kapoor', N'Vikram Chauhan', -17, 780, N'Completed', N'Routine BP check and refill of regular medicines.', NULL, NULL),
    (N'Vandana Kapoor', N'Sakshi Bansal', -17, 870, N'Completed', N'Cough and cold for a week, now with a sore throat and mild fever.', NULL, NULL),
    (N'Deepa Krishnan', N'Meenakshi Sundaram', -16, 600, N'Completed', N'Lower back pain spreading to the left leg for 2 weeks.', NULL, NULL),
    (N'Vandana Kapoor', N'Jaspreet Gill', -16, 690, N'Completed', N'Home BP readings around 160/100 for 5 days with a morning headache.', NULL, NULL),
    (N'Fatima Sheikh', N'Anjali Desai', -16, 840, N'NoShow', N'Burning during urination with lower abdominal pain.', NULL, NULL),
    (N'Mohan Ramaswamy', N'Rukmini Das', -15, 630, N'Completed', N'CKD follow-up. Creatinine was 2.4 in the last report.', NULL, NULL),
    (N'Prakash Rao', N'Pradeep Nambiar', -14, 720, N'Completed', N'Tingling and numbness in both feet. Diabetes review.', NULL, NULL),
    (N'Manish Agarwal', N'Aryan Mahajan', -14, 780, N'Scheduled', N'Vomiting and loose motions since morning. Drinking very little water.', NULL, NULL),
    (N'Tanvi Deshpande', N'Chetan Salunkhe', -14, 870, N'Completed', N'Hair fall increasing for 3 months, with patchy bald spots.', NULL, NULL),
    (N'Shalini Bhattacharya', N'Lata Gaikwad', -14, 900, N'Completed', N'Pounding heartbeat and BP readings above 150/95 for a week.', NULL, NULL),
    (N'Leena Thomas', N'Lata Gaikwad', -13, 630, N'Completed', N'Anxiety and panic episodes with a racing heart, afraid to go out.', NULL, NULL),
    (N'Prakash Rao', N'Mamta Sinha', -13, 870, N'Completed', N'High fever (about 102 F) for 3 days with body ache and chills.', NULL, NULL),
    (N'Shalini Bhattacharya', N'Ramesh Naik', -12, 660, N'Scheduled', N'Diabetic, with occasional chest heaviness while walking.', NULL, NULL),
    (N'Aarti Chopra', N'Nandini Rao', -12, 780, N'Scheduled', N'Heavy bleeding during periods with abdominal cramps.', NULL, NULL),
    (N'Shalini Bhattacharya', N'Lata Gaikwad', -12, 810, N'Scheduled', N'BP stays high (170/105) even on medicines. Headache and giddiness.', NULL, NULL),
    (N'Fatima Sheikh', N'Sakshi Bansal', -12, 930, N'Scheduled', N'Home pregnancy test is positive. First check-up and scan.', NULL, NULL),
    (N'Aarti Chopra', N'Revathi Narayanan', -11, 540, N'Scheduled', N'Irregular periods for the last 4 months.', NULL, NULL),
    (N'Nikhil Joshi', N'Revathi Narayanan', -11, 750, N'Scheduled', N'Tremors in both hands, worse when holding a cup.', NULL, NULL),
    (N'Deepa Krishnan', N'Usha Venkatesh', -10, 990, N'Scheduled', N'Follow-up after a forearm fracture, cast removal review.', NULL, NULL),
    (N'Sunanda Mukherjee', N'Komal Jagtap', -9, 720, N'Scheduled', N'Daily headaches and trouble sleeping for a month.', NULL, NULL),
    (N'Rohini Kulshreshtha', N'Advait Kelkar', -9, 930, N'Scheduled', N'Lips swelled up after eating something. Parents want an allergy review.', NULL, NULL),
    (N'Fatima Sheikh', N'Bhavna Trivedi', -9, 960, N'Scheduled', N'Home pregnancy test is positive. First check-up and scan.', NULL, NULL),
    (N'Aditya Menon', N'Jaspreet Gill', -9, 990, N'Completed', N'BP stays high (170/105) even on medicines. Headache and giddiness.', NULL, NULL),
    (N'Aarti Chopra', N'Meenakshi Sundaram', -8, 720, N'Cancelled', N'Wants advice on family planning.', N'Doctor', N'Doctor has to attend a medical conference.'),
    (N'Deepa Krishnan', N'Ramesh Naik', -8, 900, N'Scheduled', N'Both knees are painful and stiff in the morning. Walking has become difficult.', NULL, NULL),
    (N'Pallavi Hegde', N'Tara Fernandes', -6, 870, N'Scheduled', N'Sore throat and a changed voice for 3 weeks.', NULL, NULL),
    (N'Vivek Naidu', N'Zoya Merchant', -6, 930, N'Scheduled', N'Ringing in the ears and dizziness.', NULL, NULL),
    (N'Rohini Kulshreshtha', N'Advait Kelkar', -6, 960, N'Scheduled', N'Lips swelled up after eating something. Parents want an allergy review.', NULL, NULL),
    (N'Aarti Chopra', N'Sneha Kulkarni', -5, 570, N'Scheduled', N'Reduced baby movements since morning, wants to be checked.', NULL, NULL),
    (N'Vivek Naidu', N'Aryan Mahajan', -5, 780, N'Scheduled', N'Blocked nose at night making the asthma worse.', NULL, NULL),
    (N'Gurpreet Bedi', N'Revathi Narayanan', -5, 810, N'Cancelled', N'Both knees are painful and stiff in the morning. Walking has become difficult.', N'Patient', NULL),
    (N'Aditya Menon', N'Gopal Krishnamurthy', -5, 930, N'Scheduled', N'Diabetic, with occasional chest heaviness while walking.', NULL, NULL),
    (N'Rekha Srinivasan', N'Ritu Singhal', -4, 720, N'Cancelled', N'Frequent bruising and gum bleeding for 2 weeks.', N'Doctor', NULL),
    (N'Gurpreet Bedi', N'Ramesh Naik', -4, 900, N'Completed', N'Knee pain getting worse, asking about injections or surgery.', NULL, NULL),
    (N'Vivek Naidu', N'Komal Jagtap', -3, 630, N'Scheduled', N'Repeated tonsillitis, four episodes this year.', NULL, NULL),
    (N'Rohini Kulshreshtha', N'Myra Kapoor', -3, 780, N'Completed', N'Fever and a very sore throat again, the fifth time this year.', NULL, NULL),
    (N'Fatima Sheikh', N'Lata Gaikwad', -2, 750, N'Cancelled', N'Wants advice on family planning.', N'Patient', N'Family emergency.'),
    (N'Harish Venkataraman', N'Nandini Rao', -2, 930, N'Scheduled', N'Tired all the time and gaining weight. Thyroid levels need rechecking.', NULL, NULL),
    (N'Vivek Naidu', N'Zoya Merchant', -2, 960, N'Scheduled', N'Sneezing and watery eyes every morning. Dust allergy.', NULL, NULL),
    (N'Aditya Menon', N'Ritesh Agrawal', -1, 630, N'NoShow', N'Sudden chest tightness and sweating last night, settled in 10 minutes.', NULL, NULL),
    (N'Gurpreet Bedi', N'Revathi Narayanan', -1, 690, N'Scheduled', N'Knee pain getting worse, asking about injections or surgery.', NULL, NULL),
    (N'Jayesh Parekh', N'Zoya Merchant', 0, 540, N'Scheduled', N'Bad breath and sensitivity in several teeth.', NULL, NULL),
    (N'Harish Venkataraman', N'Gopal Krishnamurthy', 0, 660, N'Scheduled', N'Swollen feet and passing less urine. Known kidney disease.', NULL, NULL),
    (N'Vivek Naidu', N'Aryan Mahajan', 0, 660, N'Scheduled', N'Blocked nose at night making the asthma worse.', NULL, NULL),
    (N'Aditya Menon', N'Ajay Mishra', 0, 870, N'Scheduled', N'Dizziness and near-fainting twice this week.', NULL, NULL),
    (N'Rohini Kulshreshtha', N'Aryan Mahajan', 0, 870, N'Scheduled', N'Wheezing and a night cough. Needs asthma review.', NULL, NULL),
    (N'Pallavi Hegde', N'Aryan Mahajan', 0, 900, N'Scheduled', N'Loud snoring and waking up tired every morning.', NULL, NULL),
    (N'Vandana Kapoor', N'Nisha Chandra', 0, 900, N'Scheduled', N'Loose motions and vomiting since last night. Feeling very weak.', NULL, NULL),
    (N'Neelam Saxena', N'Harleen Kaur', 0, 930, N'Scheduled', N'Yearly health check-up. No complaints.', NULL, NULL),
    (N'Neelam Saxena', N'Manoj Tripathi', 0, 960, N'Scheduled', N'Home BP readings around 160/100 for 5 days with a morning headache.', NULL, NULL),
    (N'Shalini Bhattacharya', N'Yash Thakkar', 1, 900, N'Scheduled', N'Family history of heart attack. Wants a heart check-up and an ECG.', NULL, NULL),
    (N'Sunanda Mukherjee', N'Meenakshi Sundaram', 1, 930, N'Scheduled', N'Burning pain in both feet at night. Diabetic neuropathy suspected.', NULL, NULL),
    (N'Tanvi Deshpande', N'Imran Ansari', 2, 630, N'Scheduled', N'Hives all over the body after starting a new medicine.', NULL, NULL),
    (N'Tanvi Deshpande', N'Meenakshi Sundaram', 2, 750, N'Scheduled', N'Dry, itchy skin and a slow-healing sore on the leg.', NULL, NULL),
    (N'Fatima Sheikh', N'Charu Goyal', 2, 840, N'Scheduled', N'Heavy bleeding during periods with abdominal cramps.', NULL, NULL),
    (N'Neelam Saxena', N'Sneha Kulkarni', 2, 870, N'Scheduled', N'Looks pale and gets tired easily. Wants the haemoglobin checked.', NULL, NULL),
    (N'Nikhil Joshi', N'Gopal Krishnamurthy', 2, 900, N'Scheduled', N'Burning pain in both feet at night. Diabetic neuropathy suspected.', NULL, NULL),
    (N'Aarti Chopra', N'Harleen Kaur', 4, 720, N'Scheduled', N'Very tired and dizzy during periods. Low haemoglobin before.', NULL, NULL),
    (N'Aditya Menon', N'Tarun Sethi', 4, 810, N'Scheduled', N'Breathlessness while walking short distances for the last two weeks.', NULL, NULL),
    (N'Rekha Srinivasan', N'Tarun Sethi', 4, 870, N'Scheduled', N'Family history of thalassaemia. Wants screening.', NULL, NULL),
    (N'Rekha Srinivasan', N'Sarita Joshi', 5, 540, N'Scheduled', N'Low platelet count after a viral fever, needs a review.', NULL, NULL),
    (N'Leena Thomas', N'Tarun Sethi', 5, 780, N'Cancelled', N'Low again after a family loss, wants to adjust the treatment.', N'Patient', N'Travelling out of town on that day.'),
    (N'Vandana Kapoor', N'Usha Venkatesh', 6, 540, N'Scheduled', N'Routine BP check and refill of regular medicines.', NULL, NULL),
    (N'Harish Venkataraman', N'Ramesh Naik', 6, 630, N'Cancelled', N'Fasting sugar has been around 210 mg/dL this week. Very thirsty and passing urine often.', N'Patient', N'Family emergency.'),
    (N'Sunanda Mukherjee', N'Ritesh Agrawal', 6, 780, N'Cancelled', N'Migraine attacks twice a week now. Current medicine is not helping.', N'Patient', N'Family emergency.'),
    (N'Deepa Krishnan', N'Manoj Tripathi', 6, 990, N'Scheduled', N'Wrist pain and numb fingers at night.', NULL, NULL),
    (N'Neelam Saxena', N'Sneha Kulkarni', 7, 690, N'Cancelled', N'Burning sensation while passing urine since 2 days.', N'Patient', N'Booked for the wrong date by mistake.'),
    (N'Tanvi Deshpande', N'Rukmini Das', 7, 900, N'Scheduled', N'Fungal infection in the groin with itching and ring-shaped patches.', NULL, NULL),
    (N'Gurpreet Bedi', N'Meenakshi Sundaram', 7, 960, N'Scheduled', N'Knee pain getting worse, asking about injections or surgery.', NULL, NULL),
    (N'Vandana Kapoor', N'Charu Goyal', 8, 690, N'Scheduled', N'Needs a medical fitness certificate for a new job.', NULL, NULL),
    (N'Aarti Chopra', N'Sneha Kulkarni', 8, 780, N'Scheduled', N'Routine antenatal check-up. Mild swelling in the feet.', NULL, NULL),
    (N'Tanvi Deshpande', N'Meenakshi Sundaram', 8, 780, N'Scheduled', N'Dry, itchy skin and a slow-healing sore on the leg.', NULL, NULL),
    (N'Fatima Sheikh', N'Zoya Merchant', 8, 840, N'Scheduled', N'Lower abdominal pain and white discharge for 2 weeks.', NULL, NULL),
    (N'Tanvi Deshpande', N'Kavya Shenoy', 9, 660, N'Scheduled', N'Itchy red rashes on both arms for 2 weeks, getting worse.', NULL, NULL),
    (N'Mohan Ramaswamy', N'Gopal Krishnamurthy', 9, 690, N'Scheduled', N'Raised creatinine found in a routine health check.', NULL, NULL),
    (N'Smita Kamat', N'Myra Kapoor', 9, 840, N'Scheduled', N'Wisdom tooth pain with swelling around the gum.', NULL, NULL),
    (N'Shalini Bhattacharya', N'Poornima Hiremath', 9, 990, N'Scheduled', N'High cholesterol (LDL 190). Wants a cardiac risk assessment.', NULL, NULL),
    (N'Aditya Menon', N'Yash Thakkar', 10, 630, N'Scheduled', N'Swelling in both ankles by evening.', NULL, NULL),
    (N'Rekha Srinivasan', N'Mamta Sinha', 10, 690, N'Scheduled', N'Always tired and pale. Haemoglobin was 8.2 in the last report.', NULL, NULL),
    (N'Vandana Kapoor', N'Maya Kamble', 10, 780, N'Scheduled', N'Not sleeping well for a month, feeling stressed at work.', NULL, NULL),
    (N'Neelam Saxena', N'Revathi Narayanan', 10, 810, N'Scheduled', N'Home BP readings around 160/100 for 5 days with a morning headache.', NULL, NULL),
    (N'Jayesh Parekh', N'Myra Kapoor', 10, 990, N'Scheduled', N'Severe toothache in a lower molar, worse with hot drinks.', NULL, NULL),
    (N'Leena Thomas', N'Tarun Sethi', 11, 660, N'Scheduled', N'Follow-up on the antidepressant. Feeling somewhat better.', NULL, NULL),
    (N'Manish Agarwal', N'Advait Kelkar', 11, 780, N'Scheduled', N'Lips swelled up after eating something. Parents want an allergy review.', NULL, NULL),
    (N'Mohan Ramaswamy', N'Bhavna Trivedi', 11, 930, N'Scheduled', N'Pain in the left flank and blood in the urine.', NULL, NULL),
    (N'Leena Thomas', N'Shabana Pathan', 12, 540, N'Scheduled', N'Follow-up on the antidepressant. Feeling somewhat better.', NULL, NULL),
    (N'Neelam Saxena', N'Imran Ansari', 12, 990, N'Cancelled', N'Wheezing at night and using the inhaler more often this week.', N'Clinic', N'Clinic closed for maintenance work.'),
    (N'Neelam Saxena', N'Meenakshi Sundaram', 13, 600, N'Scheduled', N'Tingling and numbness in both feet. Diabetes review.', NULL, NULL),
    (N'Vandana Kapoor', N'Revathi Narayanan', 13, 750, N'Scheduled', N'Routine BP check and refill of regular medicines.', NULL, NULL),
    (N'Pallavi Hegde', N'Imran Ansari', 13, 780, N'Scheduled', N'Sneezing and watery eyes every morning. Dust allergy.', NULL, NULL),
    (N'Vandana Kapoor', N'Farida Shaikh', 13, 900, N'Cancelled', N'Fasting sugar has been around 210 mg/dL this week. Very thirsty and passing urine often.', N'Patient', N'Clash with a work meeting. Will rebook next week.'),
    (N'Tanvi Deshpande', N'Farida Shaikh', 13, 930, N'Scheduled', N'Dry, itchy skin and a slow-healing sore on the leg.', NULL, NULL),
    (N'Rohini Kulshreshtha', N'Myra Kapoor', 13, 990, N'Scheduled', N'Fever and a very sore throat again, the fifth time this year.', NULL, NULL),
    (N'Deepa Krishnan', N'Revathi Narayanan', 14, 630, N'Scheduled', N'Both knees are painful and stiff in the morning. Walking has become difficult.', NULL, NULL),
    (N'Vandana Kapoor', N'Usha Venkatesh', 14, 690, N'Scheduled', N'Routine BP check and refill of regular medicines.', NULL, NULL),
    (N'Harish Venkataraman', N'Varun Bajaj', 14, 720, N'Scheduled', N'Dizziness and weakness when getting up from bed for a week.', NULL, NULL),
    (N'Nikhil Joshi', N'Pradeep Nambiar', 14, 810, N'Scheduled', N'Burning pain in both feet at night. Diabetic neuropathy suspected.', NULL, NULL),
    (N'Rakesh Tiwari', N'Imran Ansari', 15, 690, N'Scheduled', N'Eye pain and sensitivity to light since yesterday.', NULL, NULL),
    (N'Rohini Kulshreshtha', N'Advait Kelkar', 15, 750, N'Scheduled', N'Lips swelled up after eating something. Parents want an allergy review.', NULL, NULL),
    (N'Jayesh Parekh', N'Dinesh Oswal', 15, 900, N'Cancelled', N'Bleeding gums while brushing for a month.', N'Patient', N'Booked for the wrong date by mistake.'),
    (N'Rakesh Tiwari', N'Manoj Tripathi', 15, 990, N'Scheduled', N'Headache behind the eyes and blurred vision with high BP.', NULL, NULL)
) AS v (DoctorName, PatientName, WorkDay, MinutesFromMidnight, Status, Reason, CancelledBy, CancelReason)
JOIN doctors.Doctors d ON d.FirstName + N' ' + d.LastName = v.DoctorName
JOIN patients.Patients p ON p.FirstName + N' ' + p.LastName = v.PatientName
JOIN @days dy ON dy.WorkDay = v.WorkDay
WHERE NOT EXISTS (SELECT 1 FROM appointments.Appointments a
                  WHERE a.DoctorId = d.Id AND a.PatientId = p.Id AND a.StartsAt = DATEADD(MINUTE, v.MinutesFromMidnight, dy.Day));
PRINT CONCAT(N'Appointments added: ', @@ROWCOUNT);

COMMIT TRANSACTION;
GO
