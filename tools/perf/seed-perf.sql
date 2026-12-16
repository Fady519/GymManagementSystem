/*
  Performance data set: tops a COPY of a gym database up to ~5,000 members, ~20,000 memberships + payments,
  ~50,000 check-ins and ~10,000 bookings, with dates relative to today, so list / search / dashboard / report
  endpoints can be measured with realistic volumes.

  NEVER run this against a real gym database. Usage (see tools/perf/README.md):
    sqlcmd -S . -E -C -d GymPerf -i tools/perf/seed-perf.sql
  It is additive and can be run again (it only adds what is missing to reach the targets).
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;   -- filtered indexes need it (sqlcmd defaults to OFF; or run sqlcmd -I)

DECLARE @TargetMembers int = 5000, @TargetCheckIns int = 50000, @TargetBookings int = 10000;
DECLARE @now datetime2 = SYSUTCDATETIME();
DECLARE @today date = CAST(@now AS date);

IF NOT EXISTS (SELECT 1 FROM Plans WHERE IsDeleted = 0 AND IsActive = 1)
    THROW 50000, 'Seed the normal demo data first (--seed-demo): no active plans.', 1;

/* Numbers 1..60000 */
IF OBJECT_ID('tempdb..#n') IS NOT NULL DROP TABLE #n;
SELECT TOP (60000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n INTO #n
FROM sys.all_objects a CROSS JOIN sys.all_objects b;

/* ---------- Members ---------- */
DECLARE @have int = (SELECT COUNT(*) FROM Members WHERE IsDeleted = 0);
DECLARE @add int = @TargetMembers - @have;
IF @add > 0
BEGIN
    DECLARE @first TABLE (i int IDENTITY(0,1), name nvarchar(30));
    INSERT @first (name) VALUES (N'Ahmed'),(N'Mohamed'),(N'Mahmoud'),(N'Omar'),(N'Youssef'),(N'Karim'),(N'Mostafa'),(N'Hassan'),
        (N'Ali'),(N'Khaled'),(N'Nour'),(N'Mariam'),(N'Salma'),(N'Yasmin'),(N'Hana'),(N'Farida'),(N'Laila'),(N'Aya'),(N'Rana'),(N'Dina');
    DECLARE @last TABLE (i int IDENTITY(0,1), name nvarchar(30));
    INSERT @last (name) VALUES (N'Hassan'),(N'Ibrahim'),(N'Abdelrahman'),(N'El-Sayed'),(N'Mansour'),(N'Fathy'),(N'Saleh'),(N'Ramadan'),
        (N'Farouk'),(N'Shawky'),(N'Naguib'),(N'Gamal'),(N'Zaki'),(N'Hamdy'),(N'Lotfy');

    DECLARE @base int = (SELECT ISNULL(MAX(Id), 0) FROM Members);
    INSERT Members (Name, Email, Phone, DateOfBirth, Gender, CheckInToken, CreatedAt, IsDeleted, Address_City)
    SELECT
        f.name + N' ' + l.name,
        CONCAT('perf', @base + x.n, '@perf.local'),
        CONCAT('015', RIGHT(CONCAT('00000000', @base + x.n), 8)),
        DATEADD(day, -(6570 + (x.n * 37) % 12000), @today),
        CASE WHEN (x.n % 20) >= 10 THEN 'Female' ELSE 'Male' END,
        LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', '')),
        DATEADD(minute, -((x.n * 7919) % (60 * 24 * 730)), @now),
        0,
        N'Nasr City'
    FROM #n x
    JOIN @first f ON f.i = x.n % 20
    JOIN @last l ON l.i = (x.n / 20) % 15
    WHERE x.n <= @add;
END

/* ---------- Memberships + payments (about 4 per member: 3 past + current for most) ---------- */
DECLARE @plans TABLE (rn int IDENTITY(0,1), Id int, Name nvarchar(200), NameAr nvarchar(200), Price decimal(18,2), Days int);
INSERT @plans (Id, Name, NameAr, Price, Days)
SELECT Id, Name, NameAr, Price, DurationDays FROM Plans WHERE IsDeleted = 0 AND IsActive = 1 ORDER BY Id;
DECLARE @planCount int = (SELECT COUNT(*) FROM @plans);
DECLARE @staff int = (SELECT TOP 1 u.Id FROM AspNetUsers u JOIN AspNetUserRoles ur ON ur.UserId = u.Id JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE r.Name = 'Admin' ORDER BY u.Id);

IF OBJECT_ID('tempdb..#newms') IS NOT NULL DROP TABLE #newms;
CREATE TABLE #newms (MembershipId int, PricePaid decimal(18,2), StartDate datetime2, k int);

;WITH targets AS (
    SELECT m.Id AS MemberId, ROW_NUMBER() OVER (ORDER BY m.Id) AS rn
    FROM Members m
    WHERE m.IsDeleted = 0 AND m.Email LIKE 'perf%@perf.local'
      AND NOT EXISTS (SELECT 1 FROM Memberships ms WHERE ms.MemberId = m.Id)
),
slots AS (
    SELECT t.MemberId, t.rn, k.k, p.Id AS PlanId, p.Name, p.NameAr, p.Price, p.Days
    FROM targets t
    CROSS JOIN (VALUES (0),(1),(2),(3)) k(k)
    JOIN @plans p ON p.rn = (t.rn + k.k) % @planCount
    -- k = 3 is the current membership: 70% of members have one
    WHERE k.k < 3 OR t.rn % 10 < 7
)
INSERT Memberships (MemberId, PlanId, PlanName, PlanNameAr, PricePaid, DurationDays, StartDate, EndDate, Status, FrozenUntil, CancelledAt, TotalFrozenDays, CreatedAt)
OUTPUT inserted.Id, inserted.PricePaid, inserted.StartDate, 0 INTO #newms (MembershipId, PricePaid, StartDate, k)
SELECT s.MemberId, s.PlanId, s.Name, s.NameAr, s.Price, s.Days,
       st.StartDate, DATEADD(day, s.Days, st.StartDate),
       CASE WHEN s.k < 3 THEN 'Active' WHEN s.rn % 50 = 0 THEN 'Frozen' WHEN s.rn % 40 = 0 THEN 'Cancelled' ELSE 'Active' END,
       CASE WHEN s.k = 3 AND s.rn % 50 = 0 THEN DATEADD(day, 7, @now) END,
       CASE WHEN s.k = 3 AND s.rn % 50 <> 0 AND s.rn % 40 = 0 THEN @now END,
       0, st.StartDate
FROM slots s
CROSS APPLY (SELECT CASE WHEN s.k = 3
                         THEN DATEADD(day, -((s.rn * 13) % s.Days), @now)              -- current: started within its duration
                         ELSE DATEADD(day, -((4 - s.k) * 100 + (s.rn % 60)), @now)      -- past: 100-400 days ago
                    END AS StartDate) st;

INSERT Payments (MembershipId, Amount, Method, Type, PaidAt, ReceivedByUserId, CreatedAt, Reference)
SELECT n.MembershipId, n.PricePaid,
       CASE n.MembershipId % 6 WHEN 0 THEN 'Cash' WHEN 1 THEN 'Card' WHEN 2 THEN 'InstaPay' WHEN 3 THEN 'MobileWallet' WHEN 4 THEN 'BankTransfer' ELSE 'Cash' END,
       'Purchase', n.StartDate, @staff, n.StartDate,
       CASE WHEN n.MembershipId % 6 IN (2, 3, 4) THEN CONCAT('REF-', n.MembershipId) END
FROM #newms n;

/* ---------- Check-ins (one allowed per member per day, some refused) ---------- */
DECLARE @haveCi int = (SELECT COUNT(*) FROM CheckIns);
IF @haveCi < @TargetCheckIns
BEGIN
    DECLARE @members TABLE (rn int IDENTITY(0,1), Id int);
    INSERT @members (Id) SELECT Id FROM Members WHERE IsDeleted = 0 AND Email LIKE 'perf%@perf.local' ORDER BY Id;
    DECLARE @mc int = (SELECT COUNT(*) FROM @members);

    ;WITH c AS (
        SELECT x.n, m.Id AS MemberId,
               DATEADD(minute, 6 * 60 + (x.n * 37) % (16 * 60), CAST(DATEADD(day, -(x.n / @mc) % 365, @today) AS datetime2)) AS At,
               CASE WHEN x.n % 25 = 0 THEN 'Denied' ELSE 'Allowed' END AS Result
        FROM #n x
        JOIN @members m ON m.rn = x.n % @mc
        WHERE x.n <= @TargetCheckIns - @haveCi
    )
    INSERT CheckIns (MemberId, MembershipId, CheckedInAt, Day, Result, DenyReason, CheckedByUserId, CreatedAt)
    SELECT c.MemberId,
           (SELECT TOP 1 ms.Id FROM Memberships ms WHERE ms.MemberId = c.MemberId AND ms.StartDate <= c.At AND ms.EndDate > c.At ORDER BY ms.EndDate DESC),
           c.At, CAST(c.At AS date), c.Result,
           CASE WHEN c.Result = 'Denied' THEN 'NoMembership' END,
           @staff, c.At
    FROM c
    WHERE c.Result = 'Denied'
       OR NOT EXISTS (SELECT 1 FROM CheckIns e WHERE e.MemberId = c.MemberId AND e.Day = CAST(c.At AS date) AND e.Result = 'Allowed');
END

/* ---------- Bookings on existing sessions ---------- */
DECLARE @haveB int = (SELECT COUNT(*) FROM Bookings);
IF @haveB < @TargetBookings
BEGIN
    DECLARE @sessions TABLE (rn int IDENTITY(0,1), Id int, Capacity int, StartDate datetime2);
    INSERT @sessions (Id, Capacity, StartDate) SELECT Id, Capacity, StartDate FROM Sessions WHERE Status <> 'Cancelled' ORDER BY Id;
    DECLARE @sc int = (SELECT COUNT(*) FROM @sessions);
    DECLARE @pm TABLE (rn int IDENTITY(0,1), Id int);
    INSERT @pm (Id) SELECT Id FROM Members WHERE IsDeleted = 0 AND Email LIKE 'perf%@perf.local' ORDER BY Id;
    DECLARE @pmc int = (SELECT COUNT(*) FROM @pm);

    ;WITH b AS (
        SELECT DISTINCT s.Id AS SessionId, s.StartDate, m.Id AS MemberId
        FROM #n x
        JOIN @sessions s ON s.rn = x.n % @sc
        JOIN @pm m ON m.rn = (x.n * 7) % @pmc
        WHERE x.n <= (@TargetBookings - @haveB) * 2
    )
    INSERT Bookings (MemberId, SessionId, Status, CreatedAt)
    SELECT TOP (@TargetBookings - @haveB) b.MemberId, b.SessionId,
           CASE WHEN b.StartDate < @now THEN CASE WHEN b.MemberId % 5 = 0 THEN 'Booked' ELSE 'Attended' END ELSE 'Booked' END,
           DATEADD(day, -2, b.StartDate)
    FROM b
    WHERE NOT EXISTS (SELECT 1 FROM Bookings e WHERE e.SessionId = b.SessionId AND e.MemberId = b.MemberId)
      AND (SELECT COUNT(*) FROM Bookings e WHERE e.SessionId = b.SessionId AND e.Status <> 'Cancelled') < (SELECT Capacity FROM Sessions WHERE Id = b.SessionId);
END

SELECT 'Members' AS [table], COUNT(*) AS [rows] FROM Members
UNION ALL SELECT 'Memberships', COUNT(*) FROM Memberships
UNION ALL SELECT 'Payments', COUNT(*) FROM Payments
UNION ALL SELECT 'CheckIns', COUNT(*) FROM CheckIns
UNION ALL SELECT 'Bookings', COUNT(*) FROM Bookings
UNION ALL SELECT 'Sessions', COUNT(*) FROM Sessions;
