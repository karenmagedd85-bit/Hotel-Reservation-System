# Hotel System (merged project)

All pages are now in ONE project and linked together.

Open `HotelSystem.csproj` in Visual Studio 2022 (needs the .NET 8 SDK), then Start.

## Login accounts
`Core/UserStore.cs` reads active accounts from `dbo.AppUsers`. The database setup script creates the table but does not add a password or account. Create local demo users in SQL Server as described below, and do not commit real passwords or generated credentials.

## Permissions (Core/Session.cs -> CanAccess)
| Page                  | Admin | Receptionist |
|-----------------------|:-----:|:------------:|
| Dashboard             |  yes  |     yes      |
| Customers             |  yes  |     yes      |
| Reservations          |  yes  |     yes      |
| Payments              |  yes  |     yes      |
| Rooms                 |  yes  |     no       |
| Reports & Statistics  |  yes  |     no       |

Pages the receptionist cannot open appear greyed out in the sidebar, and are also blocked in code.

## Database setup
- Install SQL Server Express and use the instance `localhost\SQLEXPRESS`, which matches `Core/Db.cs`.
- In SQL Server Management Studio, run `Database/CreateHotelSystemDb.sql`, then run `Database/AddValidationConstraints.sql` against `HotelSystemDb`.
- The setup script creates the tables used by the app and adds three sample rooms. It deliberately does not create login credentials.
- To add a local user, insert a row into `dbo.AppUsers` with a SHA-256 hash of the password's UTF-16 bytes, matching `Core/UserStore.cs`. Example for local use (replace the placeholder before executing; do not commit the changed script):

```sql
DECLARE @Password NVARCHAR(100) = N'<choose-a-local-password>';
INSERT INTO dbo.AppUsers (Username, PasswordHash, Role, IsActive)
VALUES (N'admin', HASHBYTES('SHA2_256', CONVERT(VARBINARY(MAX), @Password)), N'Admin', 1);
```

- If SQL Server uses another instance name, update `Db.ConnectionString` before running the app. Windows Authentication is enabled in the current connection string.

## Where things are
- `Core/Nav.cs`       open pages + wires the sidebar buttons/logout of every form (one `Nav.Wire(this)` line per form)
- `Core/Session.cs`   current user/role + permissions
- `Core/UserStore.cs` username/password list (replace with a database later)
- `Forms/*`           the 7 pages: Login, Dashboard, Rooms, Customers, Reservations, Payments, Reports

## Multithreading and asynchronous work
- The Reports page has an **Export reservations CSV** action. It reads reservation rows asynchronously, formats the report on a worker task, reports progress from the number of rows processed, and supports cooperative cancellation.
- Progress updates are posted back to the Windows Forms UI thread. Completion, cancellation, and errors restore the export controls.

## TCP hotel network
- `HotelServer/` is the separate TCP server project in the solution. Start it from Visual Studio and click **Start Server**. It listens on all local network adapters on port `5000` by default.
- In the HotelSystem Dashboard click **New Hotel Client**, then connect to `127.0.0.1` and port `5000` for a same-computer demo. Click it again to open a second independent client window; connect that window to the same endpoint. For another computer, enter the server computer's LAN IP address and allow the port through Windows Firewall.
- The server accepts multiple clients concurrently. Confirmed reservations are sent to connected clients after the database transaction commits. Client messages are returned to the connected clients, and the server can broadcast reception notices.
- Messages use newline-delimited JSON over TCP. Each client can disconnect independently; the server can be stopped and restarted.

## Demonstration steps
1. In Visual Studio, set `HotelServer` as the startup project and start it.
2. Start `HotelSystem`, sign in, and open **Hotel Network** from the Dashboard.
3. Connect the first client window to `127.0.0.1:5000`. Return to the Dashboard, click **New Hotel Client** again, and connect the second client window to the same endpoint.
4. Send a client message or save a reservation. Confirm both connected clients receive the update, then disconnect one client and verify the other remains connected.
5. Open Reports and export the reservation CSV. Use **Cancel** during a large export to demonstrate cancellation, then start it again.
