
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using HotelSystem.Core;

namespace HotelSystem
{
    public partial class ReportsForm : Form
    {
        private readonly Button _exportReservationsButton = new();
        private readonly Button _cancelExportButton = new();
        private readonly ProgressBar _exportProgressBar = new();
        private readonly Label _exportStatusLabel = new();
        private CancellationTokenSource? _exportCancellation;

        // =====================================
        // SIDEBAR COLORS
        // =====================================

        private readonly Color normalColor = Color.FromArgb(6, 40, 62);
        private readonly Color hoverColor = Color.FromArgb(20, 65, 90);
        private readonly Color activeColor = Color.FromArgb(30, 83, 115);
        private readonly Color pressedColor = Color.FromArgb(3, 28, 45);
    

        // =====================================
        // CONSTRUCTOR
        // =====================================

        public ReportsForm()
        {
            InitializeComponent();

            ConfigureExportControls();
            Nav.Wire(this);

            SetupSidebarHover();
            ApplyResponsiveLayout();
        }

        // =====================================
        // SIDEBAR BUTTONS
        // =====================================




        private void Form1_Load(object sender, EventArgs e)
        {
            LoadReportsFromDatabase();
        }

        private void ConfigureExportControls()
        {
            _exportReservationsButton.Name = "btnExportReservations";
            _exportReservationsButton.Text = "Export reservations CSV";
            _exportReservationsButton.Size = new Size(210, 36);
            _exportReservationsButton.BackColor = Color.FromArgb(30, 83, 115);
            _exportReservationsButton.ForeColor = Color.White;
            _exportReservationsButton.FlatStyle = FlatStyle.Flat;
            _exportReservationsButton.FlatAppearance.BorderSize = 0;
            _exportReservationsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _exportReservationsButton.Click += ExportReservations_Click;

            _cancelExportButton.Name = "btnCancelExport";
            _cancelExportButton.Text = "Cancel";
            _cancelExportButton.Size = new Size(72, 30);
            _cancelExportButton.Enabled = false;
            _cancelExportButton.FlatStyle = FlatStyle.Flat;
            _cancelExportButton.BackColor = Color.White;
            _cancelExportButton.ForeColor = Color.FromArgb(6, 40, 62);
            _cancelExportButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _cancelExportButton.Click += (_, _) => _exportCancellation?.Cancel();

            _exportProgressBar.Name = "progressExportReservations";
            _exportProgressBar.Minimum = 0;
            _exportProgressBar.Maximum = 100;
            _exportProgressBar.Size = new Size(132, 12);
            _exportProgressBar.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            _exportStatusLabel.Name = "lblExportStatus";
            _exportStatusLabel.Text = "Ready to export reservation data.";
            _exportStatusLabel.AutoSize = true;
            _exportStatusLabel.ForeColor = Color.White;
            _exportStatusLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            pnlHeader.Controls.Add(_exportReservationsButton);
            pnlHeader.Controls.Add(_cancelExportButton);
            pnlHeader.Controls.Add(_exportProgressBar);
            pnlHeader.Controls.Add(_exportStatusLabel);
            pnlHeader.Resize += (_, _) => PositionExportControls();
            PositionExportControls();
        }

        private void PositionExportControls()
        {
            int right = Math.Max(16, pnlHeader.ClientSize.Width - 24);
            _exportReservationsButton.Location = new Point(right - _exportReservationsButton.Width, 12);
            _cancelExportButton.Location = new Point(right - _cancelExportButton.Width, 54);
            _exportProgressBar.Location = new Point(right - _cancelExportButton.Width - _exportProgressBar.Width - 8, 62);
            _exportStatusLabel.Location = new Point(Math.Max(430, right - _exportReservationsButton.Width), 82);
        }

        private async void ExportReservations_Click(object? sender, EventArgs e)
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Export reservation report",
                Filter = "CSV files (*.csv)|*.csv",
                FileName = $"hotel-reservations-{DateTime.Today:yyyy-MM-dd}.csv",
                AddExtension = true,
                DefaultExt = "csv",
                OverwritePrompt = true
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            var cancellation = new CancellationTokenSource();
            _exportCancellation = cancellation;
            _exportProgressBar.Value = 0;
            _exportReservationsButton.Enabled = false;
            _cancelExportButton.Enabled = true;
            _exportStatusLabel.Text = "Processing reservation data...";

            var progress = new Progress<ExportProgress>(update =>
            {
                bool writing = update.Status.StartsWith("Writing", StringComparison.Ordinal);
                _exportProgressBar.Style = writing ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
                if (!writing)
                    _exportProgressBar.Value = Math.Clamp(update.Percent, 0, 100);
                _exportStatusLabel.Text = update.Status;
            });

            try
            {
                await ExportReservationsCsvAsync(dialog.FileName, cancellation.Token, progress);
                _exportProgressBar.Value = 100;
                _exportStatusLabel.Text = "Completed — CSV file saved.";
            }
            catch (OperationCanceledException)
            {
                _exportStatusLabel.Text = "Cancelled — you can start the export again.";
            }
            catch (Exception ex)
            {
                _exportStatusLabel.Text = "Failed — see the error message.";
                MessageBox.Show($"The reservation report could not be exported: {ex.Message}",
                    "Report export", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _exportCancellation = null;
                cancellation.Dispose();
                if (!IsDisposed)
                {
                    _exportReservationsButton.Enabled = true;
                    _cancelExportButton.Enabled = false;
                }
            }
        }

        private async Task ExportReservationsCsvAsync(
            string filePath,
            CancellationToken cancellationToken,
            IProgress<ExportProgress> progress)
        {
            var reservations = new List<ReservationExportRow>();
            int totalRows;

            await using (var connection = new SqlConnection(Db.ConnectionString))
            {
                await connection.OpenAsync(cancellationToken);

                using (var countCommand = new SqlCommand("SELECT COUNT(*) FROM dbo.Reservations;", connection))
                    totalRows = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken));

                const string sql = @"
                    SELECT r.ReservationId, c.FullName, rm.RoomNumber,
                           r.CheckInDate, r.CheckOutDate, r.Status, r.TotalAmount
                    FROM dbo.Reservations AS r
                    INNER JOIN dbo.Customers AS c ON c.CustomerId = r.CustomerId
                    INNER JOIN dbo.Rooms AS rm ON rm.RoomId = r.RoomId
                    ORDER BY r.ReservationId;";

                using var command = new SqlCommand(sql, connection);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                int lastPercent = -1;
                while (await reader.ReadAsync(cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    reservations.Add(new ReservationExportRow(
                        Convert.ToInt32(reader["ReservationId"]),
                        Convert.ToString(reader["FullName"]) ?? string.Empty,
                        Convert.ToString(reader["RoomNumber"]) ?? string.Empty,
                        Convert.ToDateTime(reader["CheckInDate"]),
                        Convert.ToDateTime(reader["CheckOutDate"]),
                        Convert.ToString(reader["Status"]) ?? string.Empty,
                        Convert.ToDecimal(reader["TotalAmount"])));

                    int percent = totalRows == 0 ? 65 : Math.Min(65, reservations.Count * 65 / totalRows);
                    if (percent != lastPercent)
                    {
                        progress.Report(new ExportProgress(percent,
                            $"Reading {reservations.Count:N0} of {totalRows:N0} reservations..."));
                        lastPercent = percent;
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            progress.Report(new ExportProgress(70, "Formatting CSV rows..."));

            string csv = await Task.Run(() => BuildReservationsCsv(reservations, cancellationToken, progress), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            progress.Report(new ExportProgress(95, "Writing the CSV file..."));
            string temporaryPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temporaryPath, csv,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPath, filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            progress.Report(new ExportProgress(100, "Completed — CSV file saved."));
        }

        private static string BuildReservationsCsv(
            IReadOnlyList<ReservationExportRow> reservations,
            CancellationToken cancellationToken,
            IProgress<ExportProgress> progress)
        {
            var csv = new StringBuilder();
            csv.AppendLine("Reservation ID,Guest,Room,Check-in,Check-out,Status,Total Amount");
            int lastPercent = 69;

            for (int i = 0; i < reservations.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReservationExportRow row = reservations[i];
                csv.Append(row.ReservationId.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(EscapeCsv(row.Guest)).Append(',')
                    .Append(EscapeCsv(row.RoomNumber)).Append(',')
                    .Append(row.CheckIn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                    .Append(row.CheckOut.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                    .Append(EscapeCsv(row.Status)).Append(',')
                    .AppendLine(row.TotalAmount.ToString("0.00", CultureInfo.InvariantCulture));

                int percent = reservations.Count == 0 ? 95 : 70 + (i + 1) * 25 / reservations.Count;
                if (percent != lastPercent)
                {
                    progress.Report(new ExportProgress(percent,
                        $"Formatting {i + 1:N0} of {reservations.Count:N0} reservations..."));
                    lastPercent = percent;
                }
            }

            return csv.ToString();
        }

        private static string EscapeCsv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

        private sealed record ReservationExportRow(
            int ReservationId,
            string Guest,
            string RoomNumber,
            DateTime CheckIn,
            DateTime CheckOut,
            string Status,
            decimal TotalAmount);

        private readonly record struct ExportProgress(int Percent, string Status);

        private void LoadReportsFromDatabase()
        {
            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();

                LoadSummaryCards(connection);
                LoadBookingChart(connection);
                CreateRoomTypesCard(connection);
                LoadRevenueChart(connection);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load reports from the database: " + ex.Message,
                    "Reports", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadSummaryCards(SqlConnection connection)
        {
            const string sql = @"
                SELECT
                    COALESCE((SELECT SUM(Amount)
                              FROM dbo.Payments
                              WHERE Status = N'Paid'), 0) AS PaidRevenue,
                    (SELECT COUNT(*) FROM dbo.Reservations) AS ReservationCount,
                    (SELECT COUNT(*) FROM dbo.Customers) AS GuestCount,
                    (SELECT COUNT(*) FROM dbo.Rooms) AS TotalRooms,
                    (SELECT COUNT(*)
                     FROM dbo.Rooms
                     WHERE Status = N'Occupied') AS OccupiedRooms;";

            using var command = new SqlCommand(sql, connection);
            using var reader = command.ExecuteReader();

            if (!reader.Read())
                return;

            decimal paidRevenue = Convert.ToDecimal(reader["PaidRevenue"]);
            int reservationCount = Convert.ToInt32(reader["ReservationCount"]);
            int guestCount = Convert.ToInt32(reader["GuestCount"]);
            int totalRooms = Convert.ToInt32(reader["TotalRooms"]);
            int occupiedRooms = Convert.ToInt32(reader["OccupiedRooms"]);
            int occupancyPercent = totalRooms == 0
                ? 0
                : (int)Math.Round(occupiedRooms * 100.0 / totalRooms);

            lblNumRevenue.Text = $"EGP {paidRevenue:N0}";
            lblNumReservation.Text = reservationCount.ToString("N0");
            lblNumGuests.Text = guestCount.ToString("N0");
            lblNumOccupancy.Text = $"{occupancyPercent}%";

            // These labels describe the figures; they are not fabricated growth percentages.
            lblRevenueRate.Text = "Paid total";
            lblReservationRate.Text = "All time";
            lblTotalGuestsRate.Text = "Customers";
            lblOccupancrRate.Text = "Current";
            lblTotalGuests.Text = "Registered Customers";

            PositionRevenueBadge();
        }

        private void PositionRevenueBadge()
        {
            lblRevenueRate.AutoSize = true;
            lblRevenueRate.Padding = new Padding(5, 2, 5, 2);

            int rightAlignedX = pnlRevenue.ClientSize.Width - lblRevenueRate.Width - 16;
            int nextToIconX = iconTotalRevenue.Right + 10;
            int x = Math.Max(nextToIconX, rightAlignedX);
            int y = iconTotalRevenue.Top + (iconTotalRevenue.Height - lblRevenueRate.Height) / 2;

            lblRevenueRate.Location = new Point(x, Math.Max(10, y));
        }

        private void LoadBookingChart(SqlConnection connection)
        {
            chart1.Series.Clear();
            chart1.ChartAreas.Clear();
            chart1.Legends.Clear();
            chart1.BackColor = Color.White;

            var area = new ChartArea("BookingArea")
            {
                BackColor = Color.White
            };
            chart1.ChartAreas.Add(area);

            var series = new Series("Booking Status")
            {
                ChartType = SeriesChartType.Doughnut,
                IsValueShownAsLabel = true,
                Font = new Font("Segoe UI", 9)
            };
            series["DoughnutHoleSize"] = "60";
            series["PieLabelStyle"] = "Inside";

            const string sql = @"
                SELECT Status, COUNT(*) AS ReservationCount
                FROM dbo.Reservations
                GROUP BY Status
                ORDER BY Status;";

            using (var command = new SqlCommand(sql, connection))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    string status = Convert.ToString(reader["Status"]) ?? "Unknown";
                    int count = Convert.ToInt32(reader["ReservationCount"]);
                    int pointIndex = series.Points.AddXY(status, count);
                    series.Points[pointIndex].LegendText = status;
                    series.Points[pointIndex].Color = GetReservationStatusColor(status);
                }
            }

            chart1.Series.Add(series);

            var legend = new Legend
            {
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 8)
            };
            chart1.Legends.Add(legend);
        }

        private static Color GetReservationStatusColor(string status)
        {
            if (status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase))
                return Color.Green;
            if (status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
                return Color.Orange;
            if (status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                return Color.Red;

            return Color.SteelBlue;
        }

        private void CreateRoomTypesCard()
        {
            Control oldCard =
                chart2.Parent.Controls["pnlTopRoomTypes"];

            if (oldCard != null)
            {
                chart2.Parent.Controls.Remove(oldCard);
                oldCard.Dispose();
            }

            Panel card = new Panel();

            card.Name = "pnlTopRoomTypes";
            card.Size = new Size(
    chart2.Parent.ClientSize.Width - 16,
    chart2.Parent.ClientSize.Height - 100);
            card.Location = chart2.Location;
            card.Anchor =
    AnchorStyles.Top |
    AnchorStyles.Bottom |
    AnchorStyles.Left |
    AnchorStyles.Right;
            card.BackColor = Color.White;

            card.Parent = chart2.Parent;

            chart2.Visible = false;

            Label subtitle = new Label();

            subtitle.Text = "By Rooms";
            subtitle.Font = new Font("Segoe UI", 8);
            subtitle.ForeColor = Color.Gray;
            subtitle.Location = new Point(15, 15);
            subtitle.AutoSize = true;

            card.Controls.Add(subtitle);

            card.BringToFront();
        }

        private void CreateRoomTypesCard(SqlConnection connection)
        {
            var roomTypes = new List<(string RoomType, int ReservationCount)>();

            const string sql = @"
                SELECT rm.RoomType, COUNT(r.ReservationId) AS ReservationCount
                FROM dbo.Rooms AS rm
                LEFT JOIN dbo.Reservations AS r
                    ON r.RoomId = rm.RoomId
                   AND r.Status <> N'Cancelled'
                GROUP BY rm.RoomType
                ORDER BY ReservationCount DESC, rm.RoomType;";

            using (var command = new SqlCommand(sql, connection))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    roomTypes.Add((
                        Convert.ToString(reader["RoomType"]) ?? "Unknown",
                        Convert.ToInt32(reader["ReservationCount"])));
                }
            }

            CreateRoomTypesCard();

            Panel card = (Panel)chart2.Parent.Controls["pnlTopRoomTypes"]!;
            card.Controls.Clear();

            var subtitle = new Label
            {
                Text = "Reservation share by room type",
                Font = new Font("Segoe UI", 8),
                ForeColor = Color.Gray,
                Location = new Point(15, 15),
                AutoSize = true
            };
            card.Controls.Add(subtitle);

            int totalReservations = 0;
            foreach (var roomType in roomTypes)
                totalReservations += roomType.ReservationCount;

            for (int i = 0; i < roomTypes.Count; i++)
            {
                var roomType = roomTypes[i];
                int percentage = totalReservations == 0
                    ? 0
                    : (int)Math.Round(roomType.ReservationCount * 100.0 / totalReservations);

                AddRoomBar(card, roomType.RoomType, percentage, 45 + i * 55);
            }

            if (roomTypes.Count == 0)
            {
                var emptyMessage = new Label
                {
                    Text = "No room data yet.",
                    Font = new Font("Segoe UI", 9),
                    ForeColor = Color.Gray,
                    Location = new Point(15, 55),
                    AutoSize = true
                };
                card.Controls.Add(emptyMessage);
            }

            card.BringToFront();
        }

        private void AddRoomBar(
            Panel card,
            string room,
            int percentage,
            int y)
        {
            int barWidth = card.Width - 40;

            Label roomName = new Label();

            roomName.Text = room;
            roomName.Location = new Point(15, y);
            roomName.AutoSize = true;
            roomName.Font =
                new Font("Segoe UI", 9, FontStyle.Bold);

            Label percent = new Label();

            percent.Text = percentage + "%";
            percent.Location = new Point(barWidth - 5, y);
            percent.AutoSize = true;
            percent.Font =
                new Font("Segoe UI", 9, FontStyle.Bold);

            Panel backgroundBar = new Panel();

            backgroundBar.Location =
                new Point(15, y + 22);

            backgroundBar.Size =
                new Size(barWidth, 11);

            backgroundBar.BackColor =
                Color.FromArgb(230, 233, 237);

            Panel greenBar = new Panel();

            greenBar.Location = new Point(0, 0);

            greenBar.Size = new Size(
                (int)(barWidth * percentage / 100.0),
                11
            );

            greenBar.BackColor =
                Color.FromArgb(0, 135, 65);

            backgroundBar.Controls.Add(greenBar);

            card.Controls.Add(roomName);
            card.Controls.Add(percent);
            card.Controls.Add(backgroundBar);
        }

        // =====================================
        // 3. REVENUE BY MONTH - WHITE CHART
        // =====================================

        private void LoadRevenueChart(SqlConnection connection)
        {
            // Remove old chart
            Control oldChart =
                chartRevenue.Controls["revenueChart"];

            if (oldChart != null)
            {
                chartRevenue.Controls.Remove(oldChart);
                oldChart.Dispose();
            }

            // White background
            chartRevenue.BackColor = Color.White;

            Chart revenueChart = new Chart();

            revenueChart.Name = "revenueChart";
            revenueChart.Dock = DockStyle.Fill;
            revenueChart.BackColor = Color.White;
            revenueChart.BorderlineWidth = 0;
            revenueChart.Padding = new Padding(5);

            // CHART TITLE

            Title title = new Title();

            title.Text = "Revenue by Month";

            title.Font =
                new Font("Segoe UI", 12, FontStyle.Bold);

            title.ForeColor = Color.Black;

            title.Alignment =
                ContentAlignment.TopLeft;

            title.Docking = Docking.Top;

            revenueChart.Titles.Add(title);

            // CHART AREA

            ChartArea area =
                new ChartArea("RevenueArea");

            area.BackColor = Color.White;

            // X AXIS

            area.AxisX.Interval = 1;

            area.AxisX.LabelStyle.ForeColor =
                Color.Black;

            area.AxisX.LabelStyle.Font =
                new Font("Segoe UI", 9);

            area.AxisX.MajorGrid.Enabled = false;

            area.AxisX.LineColor =
                Color.FromArgb(200, 200, 200);

            area.AxisX.MajorTickMark.Enabled = false;

            // Y AXIS

            area.AxisY.Minimum = 0;

            area.AxisY.LabelStyle.ForeColor =
                Color.Black;

            area.AxisY.LabelStyle.Font =
                new Font("Segoe UI", 8);

            area.AxisY.LabelStyle.Format = "N0";

            area.AxisY.MajorGrid.Enabled = true;

            area.AxisY.MajorGrid.LineColor =
                Color.FromArgb(230, 233, 237);

            area.AxisY.LineColor = Color.Transparent;

            area.AxisY.MajorTickMark.Enabled = false;

            area.AxisY.IsStartedFromZero = true;

            revenueChart.ChartAreas.Add(area);

            // REVENUE DATA

            Series series = new Series("Revenue");

            series.ChartType =
                SeriesChartType.Column;

            series.Color =
                Color.FromArgb(38, 150, 245);

            series.BorderWidth = 0;

            series["PointWidth"] = "0.65";

            series.IsXValueIndexed = true;

            series.IsValueShownAsLabel = false;

            // Show the last six months, including months with no paid transactions.
            DateTime firstMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)
                .AddMonths(-5);
            DateTime endMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)
                .AddMonths(1);
            var monthlyRevenue = new Dictionary<DateTime, decimal>();

            const string sql = @"
                SELECT DATEFROMPARTS(YEAR(PaymentDate), MONTH(PaymentDate), 1) AS MonthStart,
                       SUM(Amount) AS Revenue
                FROM dbo.Payments
                WHERE Status = N'Paid'
                  AND PaymentDate >= @StartDate
                  AND PaymentDate < @EndDate
                GROUP BY YEAR(PaymentDate), MONTH(PaymentDate);";

            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@StartDate", SqlDbType.DateTime2).Value = firstMonth;
                command.Parameters.Add("@EndDate", SqlDbType.DateTime2).Value = endMonth;

                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    DateTime month = Convert.ToDateTime(reader["MonthStart"]);
                    monthlyRevenue[month] = Convert.ToDecimal(reader["Revenue"]);
                }
            }

            for (int i = 0; i < 6; i++)
            {
                DateTime month = firstMonth.AddMonths(i);
                monthlyRevenue.TryGetValue(month, out decimal revenue);
                series.Points.AddXY(month.ToString("MMM", CultureInfo.InvariantCulture), revenue);
            }

            revenueChart.Series.Add(series);

            // ADD TO PANEL

            chartRevenue.Controls.Add(revenueChart);

            revenueChart.BringToFront();
        }

        // =====================================
        // OTHER EVENTS
        // =====================================

        private void pictureBox1_Click(object sender, EventArgs e)
        {
        }

        private void lblPageTitle_Click(object sender, EventArgs e)
        {
        }

        private void label7_Click(object sender, EventArgs e)
        {
        }

        private void lblReservationsGrowth_Click(object sender, EventArgs e)
        {
        }

        private void pnlMonthlyRevenue_Paint(object sender, PaintEventArgs e)
        {
        }

        private void chart1_Click(object sender, EventArgs e)
        {
        }

        private void lblRoomTypes_Click(object sender, EventArgs e)
        {
        }

        private void chart2_Click(object sender, EventArgs e)
        {
        }

        private void pictureBox1_Click_1(object sender, EventArgs e)
        {
        }

        private void lblDashboard_Click(object sender, EventArgs e)
        {
        }

        private void lblRoomManagement_Click(object sender, EventArgs e)
        {
        }

        // =====================================
        // SIDEBAR HOVER & ACTIVE PAGE
        // =====================================

       
        private void SetupSidebarHover()
        {
            foreach (Control c in GetAllControls(this))
            {
                bool isSidebarItem =
                    c is Button ||
                    (c is Label &&
                     (c.Name.StartsWith("btn", StringComparison.OrdinalIgnoreCase) ||
                      c.Name.StartsWith("lab", StringComparison.OrdinalIgnoreCase)));

                if (!isSidebarItem)
                    continue;

                AppPage? targetPage = GetPageFromText(c.Text);

                if (targetPage == null)
                    continue;

                bool isActive = targetPage.Value == GetCurrentPage();

                c.BackColor = isActive ? activeColor : normalColor;
                c.ForeColor = Color.White;
                c.Cursor = Cursors.Hand;

                if (c is Button btn)
                {
                    btn.FlatStyle = FlatStyle.Flat;
                    btn.FlatAppearance.BorderSize = 0;
                    btn.FlatAppearance.MouseOverBackColor = hoverColor;
                    btn.FlatAppearance.MouseDownBackColor = pressedColor;
                    btn.UseVisualStyleBackColor = false;
                }

                c.MouseEnter += (sender, e) =>
                {
                    c.BackColor = hoverColor;
                    c.ForeColor = Color.White;
                };

                c.MouseLeave += (sender, e) =>
                {
                    c.BackColor = isActive ? activeColor : normalColor;
                    c.ForeColor = Color.White;
                };
            }
        }

        // Get all controls inside the form
        private IEnumerable<Control> GetAllControls(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                yield return control;

                foreach (Control child in GetAllControls(control))
                    yield return child;
            }
        }

        // Identify page from button text
        private AppPage? GetPageFromText(string text)
        {
            switch (text.Trim().ToLowerInvariant())
            {
                case "dashboard":
                    return AppPage.Dashboard;

                case "room management":
                case "rooms":
                case "room managment":
                    return AppPage.Rooms;

                case "customer management":
                case "customer":
                case "customers":
                    return AppPage.Customers;

                case "reservation management":
                case "reservation":
                case "reservations":
                    return AppPage.Reservations;

                case "payment":
                case "payments":
                    return AppPage.Payments;

                case "reports and statistics":
                case "report and statistics":
                case "reports and analytics":
                    return AppPage.Reports;


                default:
                    return null;
            }
        }

        // Identify currently opened form
        private AppPage GetCurrentPage()
        {
            return AppPage.Reports;
        }


        private void ApplyResponsiveLayout()
        {
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MinimumSize = new Size(1200, 800);
            this.StartPosition = FormStartPosition.CenterScreen;

            // Sidebar
            pnlSideBar.Dock = DockStyle.Left;
            pnlSideBar.Width = 400;

            // Recalculate layout whenever the form is resized
            this.Resize += (s, e) => LayoutReports();

            LayoutReports();
        }

        private void LayoutReports()
        {
            if (this.WindowState == FormWindowState.Minimized)
                return;

            int sidebarWidth = pnlSideBar.Width;
            int formWidth = this.ClientSize.Width;
            int formHeight = this.ClientSize.Height;

            // Header
            pnlHeader.Location = new Point(sidebarWidth, 0);
            pnlHeader.Size = new Size(
                formWidth - sidebarWidth,
                140
            );

            // Main content dimensions
            int startX = sidebarWidth + 25;
            int rightMargin = 25;
            int gap = 15;
            int topY = 200;

            int availableWidth = formWidth - startX - rightMargin;

            int rightWidth = Math.Max(300, (int)(availableWidth * 0.30));
            int leftWidth = availableWidth - rightWidth - gap;

            int rightX = startX + leftWidth + gap;

            // Statistics cards
            int cardGap = 10;
            int cardWidth = (leftWidth - cardGap) / 2;
            int cardHeight = 144;

            pnlRevenue.Location = new Point(startX, topY);
            pnlRevenue.Size = new Size(cardWidth, cardHeight);
            PositionRevenueBadge();

            pnlOccupancy.Location = new Point(
                startX + cardWidth + cardGap, topY
            );
            pnlOccupancy.Size = new Size(cardWidth, cardHeight);

            pnlReservation.Location = new Point(
                startX, topY + cardHeight + 10
            );
            pnlReservation.Size = new Size(cardWidth, cardHeight);

            pnlTotalGuests.Location = new Point(
                startX + cardWidth + cardGap,
                topY + cardHeight + 10
            );
            pnlTotalGuests.Size = new Size(cardWidth, cardHeight);

            // Revenue chart
            int chartY = topY + (cardHeight * 2) + 35;
            int chartHeight = Math.Max(250, formHeight - chartY - 25);

            pnlChartRevenue.Location = new Point(startX, chartY);
            pnlChartRevenue.Size = new Size(leftWidth, chartHeight);

            chartRevenue.Dock = DockStyle.Fill;

            // Booking Status
            int rightCardHeight = 300;

            pnlBookingStatus.Location = new Point(rightX, topY);
            pnlBookingStatus.Size = new Size(rightWidth, rightCardHeight);

            chart1.Location = new Point(7, 60);
            chart1.Size = new Size(
                rightWidth - 14,
                rightCardHeight - 70
            );

            // Top Room Types
            int roomTypesY = topY + rightCardHeight + 15;
            int roomTypesHeight = Math.Max(
                220,
                formHeight - roomTypesY - 25
            );

            pnlTopRoomTypes.Location = new Point(rightX, roomTypesY);
            pnlTopRoomTypes.Size = new Size(rightWidth, roomTypesHeight);
        }


    }
}
