
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using Microsoft.Data.SqlClient;
using HotelSystem.Core;
using HotelSystem.Network;

namespace HotelSystem
{
    public partial class DashboardForm : Form
    {
        private int _networkClientCount;

        public DashboardForm()
        {
            InitializeComponent();
            AddNetworkButton();
            Nav.Wire(this);
            this.Resize += (sender, e) => ResizeDashboard();
            SetupSidebarHover();
        }

        private void AddNetworkButton()
        {
            var button = new Button
            {
                Name = "btnHotelNetwork",
                Text = "New Hotel Client",
                Size = new Size(180, 38),
                BackColor = Color.FromArgb(30, 83, 115),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => OpenNetworkWindow();
            pnlHeader.Controls.Add(button);

            void PositionButton() => button.Location = new Point(
                Math.Max(20, pnlHeader.ClientSize.Width - button.Width - 24), 24);

            pnlHeader.Resize += (_, _) => PositionButton();
            PositionButton();
        }

        private void OpenNetworkWindow()
        {
            var clientForm = new HotelNetworkForm(++_networkClientCount);
            clientForm.Show(this);
        }

        // ==========================================
        // FORM LOAD
        // ==========================================


        private void Form1_Load(object sender, EventArgs e)
        {
            ConfigureDashboard();
            ApplySidebarHover();
            ResizeDashboard();

            LockRows();
            LoadDashboardData();
        }

        private void LockRows()
        {
            dgvRecentReservations.RowHeadersWidthSizeMode =
    DataGridViewRowHeadersWidthSizeMode.DisableResizing;

            dgvRecentReservations.AllowUserToResizeRows = false;

            foreach (DataGridViewRow row in dgvRecentReservations.Rows)
            {
                row.Resizable = DataGridViewTriState.False;
                row.Height = 40;
            }
            dgvRecentReservations.AllowUserToResizeRows = false;
            dgvRecentReservations.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgvRecentReservations.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

            foreach (DataGridViewRow row in dgvRecentReservations.Rows)
            {
                row.Resizable = DataGridViewTriState.False;
                row.Height = 40;
            }
        }


        // ==========================================
        // DASHBOARD CONFIGURATION
        // ==========================================

        private void ConfigureDashboard()
        {
            ApplyRoundedPanels();
            ConfigureRoomOccupancyChart();
            ConfigureBookingsChart();
            ConfigureReservationsTable();
        }

        private void ResizeDashboard()
        {
            int sidebarWidth = pnlSidebar.Width;
            int contentWidth = this.ClientSize.Width - sidebarWidth;
            int formHeight = this.ClientSize.Height;

            int margin = 15;
            int gap = 12;

            // Header
            pnlHeader.Location = new Point(sidebarWidth, 0);
            pnlHeader.Size = new Size(contentWidth, 140);

            // Four statistic cards - start below the header
            int cardWidth = (contentWidth - (margin * 2) - (gap * 3)) / 4;

            Panel[] cards =
            {
        pnltotalrooms,
        pnlavaliblerooms,
        pnloccupiedrooms,
        pnltotalbooking
    };

            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].Location = new Point(
                    sidebarWidth + margin + i * (cardWidth + gap),
                    155
                );

                cards[i].Size = new Size(cardWidth, 115);
            }

            // Charts - below the statistic cards
            int chartWidth = (contentWidth - (margin * 2) - gap) / 2;
            int chartTop = 285;
            int chartHeight = 250;

            pnlRoomOccupancy.Location =
                new Point(sidebarWidth + margin, chartTop);

            pnlRoomOccupancy.Size =
                new Size(chartWidth, chartHeight);

            pnlBookingsOverview.Location =
                new Point(sidebarWidth + margin + chartWidth + gap, chartTop);

            pnlBookingsOverview.Size =
                new Size(chartWidth, chartHeight);

            chartroomoccupancy.Location = new Point(0, 45);
            chartroomoccupancy.Size = new Size(
                pnlRoomOccupancy.ClientSize.Width,
                pnlRoomOccupancy.ClientSize.Height - 45
            );

            chart1.Location = new Point(0, 45);
            chart1.Size = new Size(
                pnlBookingsOverview.ClientSize.Width,
                pnlBookingsOverview.ClientSize.Height - 45
            );

            // Recent Reservations - use remaining screen space
            int tableTop = chartTop + chartHeight + 15;
            int maxTableHeight = Math.Max(150, formHeight - tableTop - 15);
            int rowsHeight = dgvRecentReservations.ColumnHeadersHeight +
                Math.Max(1, dgvRecentReservations.Rows.Count) * 40 + 2;
            int tablePanelHeight = Math.Min(
                maxTableHeight,
                Math.Max(180, 42 + rowsHeight));

            pnlRecentReservations.Location =
                new Point(sidebarWidth + margin, tableTop);

            pnlRecentReservations.Size = new Size(
                contentWidth - margin * 2,
                tablePanelHeight
            );

            lblRecentReservations.Location = new Point(0, 0);
            lblRecentReservations.Width = pnlRecentReservations.ClientSize.Width;

            dgvRecentReservations.Location = new Point(0, 42);
            dgvRecentReservations.Size = new Size(
                pnlRecentReservations.ClientSize.Width,
                Math.Max(100, pnlRecentReservations.ClientSize.Height - 43)
            );

            dgvRecentReservations.AllowUserToResizeRows = false;
            dgvRecentReservations.AutoSizeRowsMode =
                DataGridViewAutoSizeRowsMode.None;

            dgvRecentReservations.RowTemplate.Height = 40;

            foreach (DataGridViewRow row in dgvRecentReservations.Rows)
            {
                row.Height = 40;
                row.Resizable = DataGridViewTriState.False;
            }

            pnlRecentReservations.BringToFront();
        }



        // ==========================================
        // SIDEBAR HOVER EFFECT
        // ==========================================

        private void ApplySidebarHover()
        {
            ApplyButtonHover(btnDashboard, true);
            ApplyButtonHover(btnRoomManagement, false);
            ApplyButtonHover(btnCustomerManagement, false);
            ApplyButtonHover(btnReservationManagement, false);
            ApplyButtonHover(btnPayment, false);
            ApplyButtonHover(btnReportsandStatistics, false);
        }


          private void ApplyButtonHover(Button btn, bool isActive)
        {
            // Button colors
            Color normalColor = Color.FromArgb(6, 40, 62);
            Color hoverColor = Color.FromArgb(25, 75, 105);
            Color activeColor = Color.FromArgb(35, 105, 140);

            // Basic appearance
            btn.UseVisualStyleBackColor = false;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;

            btn.Cursor = Cursors.Hand;
            btn.ForeColor = Color.White;

            // Keep active page highlighted
            btn.BackColor = isActive ? activeColor : normalColor;

            // Mouse enters button
            btn.MouseEnter += (sender, e) =>
            {
                btn.BackColor = hoverColor;
                btn.ForeColor = Color.White;
            };

            // Mouse leaves button
            btn.MouseLeave += (sender, e) =>
            {
                btn.BackColor = isActive ? activeColor : normalColor;
                btn.ForeColor = Color.White;
            };
        }

        // ==========================================
        // ROUNDED PANELS
        // ==========================================

        private void ApplyRoundedPanels()
        {
            string[] panelNames =
            {
                "pnltotalrooms",
                "pnlavaliblerooms",
                "pnloccupiedrooms",
                "pnltotalbooking",
                "pnlRoomOccupancy",
                "pnlBookingsOverview",
                "pnlRecentReservations"
            };

            foreach (string name in panelNames)
            {
                Panel panel = FindControl<Panel>(name);

                if (panel != null)
                {
                    MakeRounded(
                        panel,
                        15,
                        Color.FromArgb(220, 225, 235),
                        1
                    );
                }
            }
        }

        private void MakeRounded(
            Panel panel,
            int radius,
            Color borderColor,
            int borderSize)
        {
            Action updateShape = () =>
            {
                if (panel.Width <= 0 || panel.Height <= 0)
                    return;

                Rectangle rect = new Rectangle(
                    0, 0,
                    panel.Width - 1,
                    panel.Height - 1
                );

                int r = Math.Min(
                    radius,
                    Math.Min(rect.Width, rect.Height) / 2
                );

                using (GraphicsPath path = CreateRoundPath(rect, r))
                {
                    Region oldRegion = panel.Region;
                    panel.Region = new Region(path);

                    if (oldRegion != null)
                        oldRegion.Dispose();
                }

                panel.Invalidate();
            };

            panel.Paint += (sender, e) =>
            {
                e.Graphics.SmoothingMode =
                    SmoothingMode.AntiAlias;

                Rectangle rect = new Rectangle(
                    0, 0,
                    panel.Width - 1,
                    panel.Height - 1
                );

                int r = Math.Min(
                    radius,
                    Math.Min(rect.Width, rect.Height) / 2
                );

                using (GraphicsPath path = CreateRoundPath(rect, r))
                using (Pen pen = new Pen(borderColor, borderSize))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            };

            panel.Resize += (sender, e) => updateShape();

            updateShape();
        }

        private GraphicsPath CreateRoundPath(
            Rectangle rect,
            int radius)
        {
            GraphicsPath path = new GraphicsPath();

            int diameter = radius * 2;

            path.AddArc(
                rect.X, rect.Y,
                diameter, diameter, 180, 90
            );

            path.AddArc(
                rect.Right - diameter,
                rect.Y,
                diameter, diameter, 270, 90
            );

            path.AddArc(
                rect.Right - diameter,
                rect.Bottom - diameter,
                diameter, diameter, 0, 90
            );

            path.AddArc(
                rect.X,
                rect.Bottom - diameter,
                diameter, diameter, 90, 90
            );

            path.CloseFigure();

            return path;
        }

        // ==========================================
        // ROOM OCCUPANCY DOUGHNUT CHART
        // ==========================================

        private void ConfigureRoomOccupancyChart()
        {
            chartroomoccupancy.Series.Clear();
            chartroomoccupancy.ChartAreas.Clear();
            chartroomoccupancy.Legends.Clear();

            ChartArea area = new ChartArea("RoomArea");
            area.BackColor = Color.Transparent;

            chartroomoccupancy.ChartAreas.Add(area);

            Legend legend = new Legend("RoomLegend");
            legend.Docking = Docking.Right;
            legend.BackColor = Color.Transparent;
            legend.Font = new Font("Segoe UI", 9);

            chartroomoccupancy.Legends.Add(legend);

            Series series = new Series("Occupancy");

            series.ChartType = SeriesChartType.Doughnut;
            series.ChartArea = "RoomArea";
            series.Legend = "RoomLegend";
            series["DoughnutRadius"] = "65";
            series.IsValueShownAsLabel = false;
            series.Label = string.Empty;
            series["PieLabelStyle"] = "Disabled";

            chartroomoccupancy.Series.Add(series);
            chartroomoccupancy.BackColor = Color.Transparent;

            lblRoomOccupancy.Text = "Room Status";
        }

        // ==========================================
        // BOOKINGS OVERVIEW CHART
        // ==========================================

        private void ConfigureBookingsChart()
        {
            chart1.Series.Clear();
            chart1.ChartAreas.Clear();
            chart1.Legends.Clear();

            ChartArea area = new ChartArea("BookingsArea");

            area.BackColor = Color.Transparent;

            area.AxisX.Interval = 1;
            area.AxisX.IsLabelAutoFit = false;
            area.AxisX.LabelStyle.IsStaggered = false;
            area.AxisX.LabelStyle.Angle = 0;
            area.AxisX.LabelStyle.Font =
                new Font("Segoe UI", 8);

            area.AxisY.Minimum = 0;

            area.AxisX.MajorGrid.Enabled = false;

            area.AxisY.MajorGrid.LineColor =
                Color.FromArgb(230, 235, 240);

            chart1.ChartAreas.Add(area);

            Series series = new Series("Bookings");

            series.ChartType = SeriesChartType.Column;
            series.ChartArea = "BookingsArea";
            series.Color = Color.RoyalBlue;
            series.IsVisibleInLegend = false;

            chart1.Series.Add(series);
            chart1.BackColor = Color.Transparent;

            lblbookingoverview.Text = "Reservations by Month";
        }

        private void LoadDashboardData()
        {
            lblnumofrooms.Text = "0";
            lblnumofavailablerooms.Text = "0";
            lblnumoccupiedrooms.Text = "0";
            lblnumtotalbooking.Text = "0";

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();

                LoadDashboardSummary(connection);
                LoadRoomOccupancyChart(connection);
                LoadBookingsChart(connection);
                LoadRecentReservations(connection);
                ResizeDashboard();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load dashboard data: " + ex.Message,
                    "Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadDashboardSummary(SqlConnection connection)
        {
            const string sql = @"
                SELECT
                    (SELECT COUNT(*) FROM dbo.Rooms) AS TotalRooms,
                    (SELECT COUNT(*) FROM dbo.Rooms WHERE Status = N'Available') AS AvailableRooms,
                    (SELECT COUNT(*) FROM dbo.Rooms WHERE Status = N'Occupied') AS OccupiedRooms,
                    (SELECT COUNT(*) FROM dbo.Reservations) AS TotalBookings;";

            using var command = new SqlCommand(sql, connection);
            using var reader = command.ExecuteReader();

            if (!reader.Read())
                return;

            lblnumofrooms.Text = Convert.ToInt32(reader["TotalRooms"]).ToString("N0");
            lblnumofavailablerooms.Text = Convert.ToInt32(reader["AvailableRooms"]).ToString("N0");
            lblnumoccupiedrooms.Text = Convert.ToInt32(reader["OccupiedRooms"]).ToString("N0");
            lblnumtotalbooking.Text = Convert.ToInt32(reader["TotalBookings"]).ToString("N0");
        }

        private void LoadRoomOccupancyChart(SqlConnection connection)
        {
            Series series = chartroomoccupancy.Series["Occupancy"];
            series.Points.Clear();

            const string sql = @"
                SELECT Status, COUNT(*) AS RoomCount
                FROM dbo.Rooms
                GROUP BY Status
                ORDER BY Status;";

            using var command = new SqlCommand(sql, connection);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                string status = Convert.ToString(reader["Status"]) ?? "Unknown";
                int roomCount = Convert.ToInt32(reader["RoomCount"]);
                int pointIndex = series.Points.AddXY(status, roomCount);
                series.Points[pointIndex].LegendText = $"{status}: {roomCount}";
                series.Points[pointIndex].Color = GetRoomStatusColor(status);
            }
        }

        private static Color GetRoomStatusColor(string status)
        {
            if (status.Equals("Available", StringComparison.OrdinalIgnoreCase))
                return Color.MediumSeaGreen;
            if (status.Equals("Occupied", StringComparison.OrdinalIgnoreCase))
                return Color.IndianRed;
            if (status.Equals("Reserved", StringComparison.OrdinalIgnoreCase))
                return Color.Goldenrod;
            if (status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase))
                return Color.Silver;

            return Color.SteelBlue;
        }

        private void LoadBookingsChart(SqlConnection connection)
        {
            Series series = chart1.Series["Bookings"];
            series.Points.Clear();

            DateTime firstMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)
                .AddMonths(-5);
            DateTime endMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)
                .AddMonths(1);

            var monthlyBookings = new Dictionary<DateTime, int>();

            const string sql = @"
                SELECT DATEFROMPARTS(YEAR(CheckInDate), MONTH(CheckInDate), 1) AS MonthStart,
                       COUNT(*) AS BookingCount
                FROM dbo.Reservations
                WHERE CheckInDate >= @StartDate
                  AND CheckInDate < @EndDate
                GROUP BY YEAR(CheckInDate), MONTH(CheckInDate);";

            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@StartDate", SqlDbType.DateTime2).Value = firstMonth;
                command.Parameters.Add("@EndDate", SqlDbType.DateTime2).Value = endMonth;

                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    DateTime month = Convert.ToDateTime(reader["MonthStart"]);
                    monthlyBookings[month] = Convert.ToInt32(reader["BookingCount"]);
                }
            }

            for (int i = 0; i < 6; i++)
            {
                DateTime month = firstMonth.AddMonths(i);
                monthlyBookings.TryGetValue(month, out int bookingCount);
                series.Points.AddXY(month.ToString("MMM", CultureInfo.InvariantCulture), bookingCount);
            }
        }

        private void LoadRecentReservations(SqlConnection connection)
        {
            dgvRecentReservations.Rows.Clear();

            const string sql = @"
                SELECT TOP (10)
                       r.ReservationId,
                       c.FullName,
                       rm.RoomNumber,
                       r.CheckInDate,
                       r.CheckOutDate,
                       r.Status
                FROM dbo.Reservations AS r
                INNER JOIN dbo.Customers AS c
                    ON c.CustomerId = r.CustomerId
                INNER JOIN dbo.Rooms AS rm
                    ON rm.RoomId = r.RoomId
                ORDER BY r.ReservationId DESC;";

            using var command = new SqlCommand(sql, connection);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                AddReservation(
                    ReservationCode.Format(reader["ReservationId"]),
                    Convert.ToString(reader["FullName"]) ?? "",
                    Convert.ToString(reader["RoomNumber"]) ?? "",
                    Convert.ToDateTime(reader["CheckInDate"]).ToString("dd/MM/yyyy"),
                    Convert.ToDateTime(reader["CheckOutDate"]).ToString("dd/MM/yyyy"),
                    Convert.ToString(reader["Status"]) ?? "");
            }

            LockRows();
        }

        // ==========================================
        // RECENT RESERVATIONS TABLE
        // ==========================================

        private void ConfigureReservationsTable()
        {
            dgvRecentReservations.ReadOnly = true;

            dgvRecentReservations.AllowUserToAddRows = false;
            dgvRecentReservations.AllowUserToDeleteRows = false;
            dgvRecentReservations.AllowUserToOrderColumns = false;
            dgvRecentReservations.AllowUserToResizeRows = false;

            dgvRecentReservations.RowHeadersVisible = false;
            dgvRecentReservations.MultiSelect = false;

            dgvRecentReservations.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;

            dgvRecentReservations.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            colBookingID.FillWeight = 115;
            colCustomerName.FillWeight = 130;
            colRoomNumber.FillWeight = 85;
            colCheckIn.FillWeight = 105;
            colCheckOut.FillWeight = 105;
            colStatus.FillWeight = 95;

            dgvRecentReservations.BackgroundColor = Color.White;
            dgvRecentReservations.BorderStyle = BorderStyle.None;

            dgvRecentReservations.EnableHeadersVisualStyles = false;

            dgvRecentReservations.ColumnHeadersDefaultCellStyle.BackColor =
                Color.FromArgb(11, 45, 66);

            dgvRecentReservations.ColumnHeadersDefaultCellStyle.ForeColor =
                Color.White;

            dgvRecentReservations.ColumnHeadersDefaultCellStyle.Font =
                new Font("Segoe UI", 10, FontStyle.Bold);

            dgvRecentReservations.ColumnHeadersHeight = 40;
            dgvRecentReservations.RowTemplate.Height = 35;

            dgvRecentReservations.DefaultCellStyle.Font =
                new Font("Segoe UI", 9);

            dgvRecentReservations.DefaultCellStyle.SelectionBackColor =
                Color.FromArgb(220, 234, 245);

            dgvRecentReservations.DefaultCellStyle.SelectionForeColor =
                Color.Black;

            if (dgvRecentReservations.Rows.Count == 0)
            {

            }
        }

        private void AddReservation(
            string bookingID,
            string customer,
            string room,
            string checkIn,
            string checkOut,
            string status)
        {
            int rowIndex = dgvRecentReservations.Rows.Add(
                bookingID,
                customer,
                room,
                checkIn,
                checkOut,
                status
            );

            DataGridViewCell statusCell =
                dgvRecentReservations.Rows[rowIndex]
                .Cells["colStatus"];

            if (status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase))
                statusCell.Style.ForeColor = Color.Green;

            else if (status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
                statusCell.Style.ForeColor = Color.DarkOrange;

            else if (status.Equals("Checked In", StringComparison.OrdinalIgnoreCase))
                statusCell.Style.ForeColor = Color.RoyalBlue;

            else if (status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                statusCell.Style.ForeColor = Color.Red;

            statusCell.Style.Font =
                new Font("Segoe UI", 9, FontStyle.Bold);
        }

        // ==========================================
        // FIND CONTROL
        // ==========================================

        private T FindControl<T>(string name)
            where T : Control
        {
            return this.Controls
                .Find(name, true)
                .FirstOrDefault() as T;
        }

        // ==========================================
        // EXISTING EVENTS
        // ==========================================

        private void btnRoomManagement_Click(object sender, EventArgs e)
        {
        }

        private void btnReportsandStatistics_Click(object sender, EventArgs e)
        {
        }

        private void piclogo_Click(object sender, EventArgs e)
        {
        }

        private void lblwelcome_Click(object sender, EventArgs e)
        {
        }

        private void panel2_Paint(object sender, PaintEventArgs e)
        {
        }

        private void lbloccupiedrooms_Click(object sender, EventArgs e)
        {
        }

        private void chart1_Click(object sender, EventArgs e)
        {
        }

        private void dgvRecentReservations_CellContentClick(
            object sender,
            DataGridViewCellEventArgs e)
        {
        }

        private void pnlHeader_Paint(object sender, PaintEventArgs e)
        {

        }

        private void lblOccupancyPercentage_Click(object sender, EventArgs e)
        {

        }
        private void btnLogout_Click(object sender, EventArgs e)
        {
            // Logout is handled by Nav.Wire (returns to the login page)
        }

        // =====================================
        // SIDEBAR HOVER & ACTIVE PAGE
        // =====================================

        private readonly Color normalColor = Color.FromArgb(6, 40, 62);
        private readonly Color hoverColor = Color.FromArgb(20, 65, 90);
        private readonly Color activeColor = Color.FromArgb(30, 83, 115);
        private readonly Color pressedColor = Color.FromArgb(3, 28, 45);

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
            return AppPage.Dashboard;
        }

    }

}
