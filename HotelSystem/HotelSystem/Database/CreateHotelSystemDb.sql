USE [master];
GO

IF DB_ID(N'HotelSystemDb') IS NULL
BEGIN
    EXEC(N'CREATE DATABASE [HotelSystemDb]');
END;
GO

USE [HotelSystemDb];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Customers
    (
        CustomerId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
        FullName NVARCHAR(150) NOT NULL,
        Phone NVARCHAR(40) NULL,
        Email NVARCHAR(255) NULL,
        NationalId NVARCHAR(50) NULL
    );
END;
GO

IF OBJECT_ID(N'dbo.Rooms', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Rooms
    (
        RoomId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Rooms PRIMARY KEY,
        RoomNumber NVARCHAR(20) NOT NULL,
        RoomType NVARCHAR(80) NOT NULL,
        PricePerNight DECIMAL(12,2) NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_Rooms_Status DEFAULT (N'Available'),
        CONSTRAINT UQ_Rooms_RoomNumber UNIQUE (RoomNumber),
        CONSTRAINT CK_Rooms_Status CHECK (Status IN (N'Available', N'Reserved', N'Occupied', N'Maintenance')),
        CONSTRAINT CK_Rooms_PricePerNight_Positive CHECK (PricePerNight > 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppUsers
    (
        Username NVARCHAR(100) NOT NULL CONSTRAINT PK_AppUsers PRIMARY KEY,
        PasswordHash VARBINARY(32) NOT NULL,
        Role NVARCHAR(30) NOT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_AppUsers_IsActive DEFAULT (1),
        CONSTRAINT CK_AppUsers_Role CHECK (Role IN (N'Admin', N'Receptionist'))
    );
END;
GO

IF OBJECT_ID(N'dbo.Reservations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Reservations
    (
        ReservationId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Reservations PRIMARY KEY,
        CustomerId INT NOT NULL,
        RoomId INT NOT NULL,
        CheckInDate DATE NOT NULL,
        CheckOutDate DATE NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_Reservations_Status DEFAULT (N'Confirmed'),
        TotalAmount DECIMAL(12,2) NOT NULL,
        CONSTRAINT FK_Reservations_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId),
        CONSTRAINT FK_Reservations_Rooms FOREIGN KEY (RoomId) REFERENCES dbo.Rooms(RoomId),
        CONSTRAINT CK_Reservations_Status CHECK (Status IN (N'Confirmed', N'Cancelled', N'Checked In', N'Checked Out')),
        CONSTRAINT CK_Reservations_CheckOut_After_CheckIn CHECK (CheckOutDate > CheckInDate),
        CONSTRAINT CK_Reservations_TotalAmount_NonNegative CHECK (TotalAmount >= 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payments
    (
        PaymentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
        ReservationId INT NOT NULL,
        Amount DECIMAL(12,2) NOT NULL,
        PaymentMethod NVARCHAR(40) NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_Payments_Status DEFAULT (N'Pending'),
        PaymentDate DATETIME2(0) NOT NULL CONSTRAINT DF_Payments_PaymentDate DEFAULT (SYSDATETIME()),
        CONSTRAINT FK_Payments_Reservations FOREIGN KEY (ReservationId) REFERENCES dbo.Reservations(ReservationId),
        CONSTRAINT CK_Payments_Status CHECK (Status IN (N'Paid', N'Pending', N'Cancelled', N'Refunded')),
        CONSTRAINT CK_Payments_Amount_Positive CHECK (Amount > 0)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Rooms)
BEGIN
    INSERT INTO dbo.Rooms (RoomNumber, RoomType, PricePerNight, Status)
    VALUES (N'101', N'Standard', 1200.00, N'Available'),
           (N'102', N'Deluxe', 1800.00, N'Available'),
           (N'201', N'Suite', 3000.00, N'Available');
END;
GO

PRINT 'HotelSystemDb schema is ready. Add local AppUsers before signing in.';
GO
