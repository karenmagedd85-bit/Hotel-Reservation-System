-- DEMO ONLY: adds many test reservations so the CSV export runs long enough
-- to show the progress bar and the Cancel button. Run DemoExportData_Remove.sql afterwards.
USE [HotelSystemDb];
GO
SET NOCOUNT ON;

DECLARE @CustomerId INT = (SELECT TOP (1) CustomerId FROM dbo.Customers ORDER BY CustomerId);
DECLARE @RoomId INT = (SELECT TOP (1) RoomId FROM dbo.Rooms ORDER BY RoomId);

IF @CustomerId IS NULL OR @RoomId IS NULL
    THROW 51100, 'Add at least one customer and one room first.', 1;

-- Year 2000 dates + Cancelled status keep these rows out of the dashboard charts and revenue.
;WITH Numbers AS
(
    SELECT TOP (300000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO dbo.Reservations (CustomerId, RoomId, CheckInDate, CheckOutDate, Status, TotalAmount)
SELECT @CustomerId, @RoomId,
       DATEADD(DAY, n % 300, '2000-01-01'),
       DATEADD(DAY, n % 300 + 1, '2000-01-01'),
       N'Cancelled', 0
FROM Numbers;

PRINT 'Demo reservations added.';
GO
