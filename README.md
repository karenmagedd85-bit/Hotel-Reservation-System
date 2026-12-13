# Grand Hotel Management System

## Project overview

The Grand Hotel Management System is a Windows desktop application for hotel staff. It combines room inventory, guest records, reservations, payments, operational reports, and TCP reception messaging in one Visual Studio solution.

## A. Problem Definition & Requirements

### Problem definition

Hotel staff need to keep room availability, guest details, reservations, check-in/check-out status, and payments consistent. Separate manual records can cause duplicate work, room conflicts, incorrect totals, and slow communication between reception desks.

### Project objectives

- Maintain hotel records in SQL Server.
- Let authorized staff manage rooms, customers, reservations, and payments.
- Validate reservation dates and room availability before saving.
- Show hotel activity through dashboards, charts, and reports.
- Keep the interface responsive during database, export, and network work.
- Allow multiple reception clients to exchange messages through a TCP server.

### Target users and actors

- **Administrator:** can access every application page, including room inventory and reports.
- **Receptionist:** can access Dashboard, Rooms, Customers, Reservations, and Payments. Reports and Statistics is restricted to the Administrator.
- **Hotel guest:** a person whose customer and reservation records are maintained by staff; guests do not sign in to this staff application.

The role permissions are checked in code through the session and navigation logic.

### Main functional requirements

- Sign in with an active database account and the role stored for that account.
- Create, view, update, remove, search, and select customer records.
- Maintain room number, type, nightly price, and status; search and filter rooms.
- Create or update reservations, calculate the stay total from room rate and dates, and reject overlapping stays for the same room.
- Cancel reservations and record check-in and check-out actions.
- Record payments and track payment method and status.
- View dashboard and report summaries, charts, and recent reservations; export reservation data to CSV.
- Connect multiple hotel clients to the TCP server, exchange messages, and receive reservation updates.

## B. Technical Documentation

### Main modules and features

The repository contains the complete Visual Studio solution at HotelSystem/HotelSystem/HotelSystem.sln.

- HotelSystem/HotelSystem/Core/ contains database access, login/session roles, navigation, and reservation helpers.
- HotelSystem/HotelSystem/Forms/ contains Login, Dashboard, Rooms, Customers, Reservations, Payments, and Reports screens.
- HotelSystem/HotelSystem/Network/ contains the TCP client, message model, and client window.
- HotelSystem/HotelSystem/HotelServer/ contains the separate Windows Forms TCP server project and server window.
- HotelSystem/HotelSystem/Database/ contains SQL Server setup, validation constraints, and optional demo-data scripts.
- HotelSystem/HotelSystem/Properties/Resources.resx contains application resources.

Each screen is a Windows Forms class with its own controls and event handlers. Shared responsibilities are separated into classes for database access, user validation, session roles, navigation, TCP client connections, and server connections.

### Technologies used

- C# and .NET 8 for Windows (net8.0-windows).
- Windows Forms for the desktop interface and event handling.
- ADO.NET through Microsoft.Data.SqlClient for SQL Server access.
- SQL Server Express with Windows Authentication for the default local setup.
- WinForms.DataVisualization for room, reservation, revenue, and room-type charts.
- GDI+ via System.Drawing.Graphics and GraphicsPath for rounded panels and card outlines.
- TcpClient, TcpListener, asynchronous tasks, and UTF-8 newline-delimited JSON for client/server messaging.

### Build and run instructions

1. Use Windows with Visual Studio 2022 and the .NET 8 SDK installed.
2. Open HotelSystem/HotelSystem/HotelSystem.sln in Visual Studio.
3. Restore NuGet packages, then choose Build Solution.
4. Set up SQL Server and create an active application account using the database steps below.
5. Start the HotelSystem project and sign in with the local account.
6. To demonstrate networking, start the HotelServer project and click Start Server in its window.

From the repository root, the command-line build is:

    dotnet build HotelSystem/HotelSystem/HotelSystem.sln

### Database setup instructions

The default connection string is in HotelSystem/HotelSystem/Core/Db.cs:

    Server=localhost\SQLEXPRESS;Database=HotelSystemDb;Trusted_Connection=True;TrustServerCertificate=True;

This uses Windows Authentication. Install and start SQL Server Express with the SQLEXPRESS instance. In SQL Server Management Studio, run these scripts in order:

1. HotelSystem/HotelSystem/Database/CreateHotelSystemDb.sql
2. HotelSystem/HotelSystem/Database/AddValidationConstraints.sql

The scripts create the tables, add sample rooms, and install validation constraints. They do not create an application login. Create a local demo account in HotelSystemDb; replace the placeholder locally and never commit a real password or generated credential:

    DECLARE @Password NVARCHAR(100) = N'<choose-a-local-password>';
    INSERT INTO dbo.AppUsers (Username, PasswordHash, Role, IsActive)
    VALUES (N'admin', HASHBYTES('SHA2_256', CONVERT(VARBINARY(MAX), @Password)), N'Admin', 1);

For a receptionist account, use Receptionist as the role. Passwords are checked as SHA-256 hashes of the password's UTF-16 bytes. If your SQL Server instance name differs, update Db.ConnectionString before running the app.

The database tables are Customers, Rooms, AppUsers, Reservations, and Payments. Reservations reference one customer and one room; a reservation may have multiple payment records. Primary/foreign keys, unique room numbers, check constraints, and application-level overlap checks protect data integrity.

### Windows Forms events

- Login role selection and the Login button validate the account and open the dashboard.
- Sidebar button clicks navigate to pages allowed by the active role.
- Room/customer grid selection loads a record; search text and status selections filter displayed rows.
- Add, update, remove, clear, confirm, cancel, check-in, and check-out buttons run their workflows and refresh affected views.
- Reservation room/date selections recalculate the room type and total; validation runs before saving.
- Payment reservation/method/status selections refresh payment details; Confirm Payment records the payment.
- Export and Cancel buttons control CSV creation and show progress.
- Connect, Send, Disconnect, Start Server, Stop Server, and Broadcast actions update network activity views.

### Graphics, visualizations, reports, and DataGridView

- Dashboard cards summarize total rooms, available rooms, occupied rooms, and bookings.
- Room Status doughnut compares Available, Reserved, Occupied, and Maintenance rooms.
- Reservations by Month columns compare reservation counts by month.
- Reports cards show paid revenue, occupancy, reservation count, and registered customers.
- Revenue by Month columns group recorded payment revenue by month.
- Booking Status doughnut shows reservation status distribution.
- Top Room Types bars compare Single, Double, and Suite reservation shares.
- Recent reservation and management grids show operational records for follow-up.

The charts use database records and refresh when the relevant screens load. The Reports page exports reservations to CSV.

### Database transactions and validation

Reservation changes are saved inside a database transaction. A reservation update is sent to connected clients only after the transaction commits successfully. Form validation and SQL constraints reject invalid prices, dates, statuses, references, and conflicting stays. Database commands use parameters for user-provided values.

### Multithreading and asynchronous programming

The Reports page reads reservation data asynchronously. CSV formatting runs on a worker task, reports progress back to the form, and supports cooperative cancellation. The export is written to a temporary file before being moved into place; incomplete output is removed after cancellation or failure.

The TCP server uses asynchronous accept, read, and write operations. It starts a handler task for each connected client, allowing concurrent clients without creating a dedicated thread per client. A lock protects the connected-client collection, and a SemaphoreSlim per connection prevents simultaneous writes from interleaving on one TCP stream. Cancellation and socket cleanup run when clients disconnect or the server stops.

### TCP server startup and client connection

- HotelServer listens on port 5000 by default and binds to all local network adapters.
- Start the HotelServer project and click Start Server.
- For a same-computer demo, open Hotel Network from the Dashboard and connect to IP 127.0.0.1, port 5000.
- Click New Hotel Client again to open a second independent client window and connect it to the same address and port.
- For another computer, enter the server computer's LAN IP address and allow inbound TCP traffic on port 5000 in Windows Firewall.
- Messages are UTF-8 JSON objects terminated by a newline. Types include client_message, reservation_update, server_notice, server_reply, ping, and error.
- Reception replies and successful reservation updates are broadcast to connected clients.

### Exception handling and reliability

Database, export, and socket errors are reported to the relevant form or server activity log. Invalid JSON receives an error response; disconnected clients are removed and their sockets are closed. The server can be stopped and restarted. Temporary export files are cleaned up after cancellation or failure, and database/network resources are disposed during cleanup.

### Testing checklist

Before submission, verify on the evaluation machine:

1. Open, restore, build, and run both projects in Visual Studio.
2. Sign in with an active database account and check role-based page access.
3. Add/search/update rooms and customers; verify validation and filters.
4. Create a reservation, verify its total and room availability, and try an overlapping stay.
5. Exercise payment, cancellation, check-in, and check-out; confirm reports reflect saved data.
6. Export the reservation CSV, observe progress, and try cancellation.
7. Start the TCP server, connect two clients, send a message, confirm both receive the reply, and disconnect one client.
8. Check visible error handling and confirm the UI stays responsive during background work.

## Public repository privacy

Do not add team member names, student IDs, passwords, or real guest information to this public repository. Use synthetic data in demo records and screenshots.
