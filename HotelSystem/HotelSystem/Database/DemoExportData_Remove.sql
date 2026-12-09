-- Removes the demo rows added by DemoExportData_Add.sql.
USE [HotelSystemDb];
GO
DELETE r
FROM dbo.Reservations AS r
WHERE r.CheckInDate < '2001-01-01'
  AND r.Status = N'Cancelled'
  AND r.TotalAmount = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.Payments p WHERE p.ReservationId = r.ReservationId);
PRINT 'Demo reservations removed.';
GO
