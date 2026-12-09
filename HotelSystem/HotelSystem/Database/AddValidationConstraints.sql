USE [HotelSystemDb];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'HotelSystemDb'
    THROW 51000, 'Run this script in the HotelSystemDb database.', 1;

IF OBJECT_ID(N'dbo.Rooms', N'U') IS NULL
   OR OBJECT_ID(N'dbo.Reservations', N'U') IS NULL
   OR OBJECT_ID(N'dbo.Payments', N'U') IS NULL
    THROW 51001, 'One or more required HotelSystemDb tables are missing.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.Rooms
        WHERE Status IS NULL
           OR Status NOT IN (N'Available', N'Reserved', N'Occupied', N'Maintenance')
           OR PricePerNight IS NULL
           OR PricePerNight <= 0
    )
        THROW 51002, 'Rooms has a missing/invalid status or a non-positive price. Fix those rows, then rerun this script.', 1;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.Reservations
        WHERE Status IS NULL
           OR Status NOT IN (N'Confirmed', N'Cancelled', N'Checked In', N'Checked Out')
           OR CheckInDate IS NULL
           OR CheckOutDate IS NULL
           OR CheckOutDate <= CheckInDate
           OR TotalAmount IS NULL
           OR TotalAmount < 0
    )
        THROW 51003, 'Reservations has an invalid status, date range, or total. Fix those rows, then rerun this script.', 1;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.Payments
        WHERE Status IS NULL
           OR Status NOT IN (N'Paid', N'Pending', N'Cancelled', N'Refunded')
           OR Amount IS NULL
           OR Amount <= 0
    )
        THROW 51004, 'Payments has an invalid status or a non-positive amount. Fix those rows, then rerun this script.', 1;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.Rooms')
          AND name = N'CK_Rooms_Status'
    )
        ALTER TABLE dbo.Rooms WITH CHECK
        ADD CONSTRAINT CK_Rooms_Status
        CHECK (Status IS NOT NULL AND Status IN
            (N'Available', N'Reserved', N'Occupied', N'Maintenance'));

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.Rooms')
          AND name = N'CK_Rooms_PricePerNight_Positive'
    )
        ALTER TABLE dbo.Rooms WITH CHECK
        ADD CONSTRAINT CK_Rooms_PricePerNight_Positive
        CHECK (PricePerNight IS NOT NULL AND PricePerNight > 0);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.Reservations')
          AND name = N'CK_Reservations_Status'
    )
        ALTER TABLE dbo.Reservations WITH CHECK
        ADD CONSTRAINT CK_Reservations_Status
        CHECK (Status IS NOT NULL AND Status IN
            (N'Confirmed', N'Cancelled', N'Checked In', N'Checked Out'));

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.Reservations')
          AND name = N'CK_Reservations_CheckOut_After_CheckIn'
    )
        ALTER TABLE dbo.Reservations WITH CHECK
        ADD CONSTRAINT CK_Reservations_CheckOut_After_CheckIn
        CHECK (CheckInDate IS NOT NULL AND CheckOutDate IS NOT NULL
               AND CheckOutDate > CheckInDate);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.Reservations')
          AND name = N'CK_Reservations_TotalAmount_NonNegative'
    )
        ALTER TABLE dbo.Reservations WITH CHECK
        ADD CONSTRAINT CK_Reservations_TotalAmount_NonNegative
        CHECK (TotalAmount IS NOT NULL AND TotalAmount >= 0);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.Payments')
          AND name = N'CK_Payments_Status'
    )
        ALTER TABLE dbo.Payments WITH CHECK
        ADD CONSTRAINT CK_Payments_Status
        CHECK (Status IS NOT NULL AND Status IN
            (N'Paid', N'Pending', N'Cancelled', N'Refunded'));

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.Payments')
          AND name = N'CK_Payments_Amount_Positive'
    )
        ALTER TABLE dbo.Payments WITH CHECK
        ADD CONSTRAINT CK_Payments_Amount_Positive
        CHECK (Amount IS NOT NULL AND Amount > 0);

    COMMIT TRANSACTION;
    PRINT 'Validation constraints are installed on HotelSystemDb.';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
