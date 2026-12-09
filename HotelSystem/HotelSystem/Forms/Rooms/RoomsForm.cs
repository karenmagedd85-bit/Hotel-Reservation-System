using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using HotelSystem.Core;

namespace HotelSystem
{
    public partial class RoomsForm : Form
    {
        private bool _isUpdatingSelection;
        private readonly Panel _roomEditorCard = new();
        private readonly Panel _roomInventoryCard = new();
        private readonly Label _roomEditorTitle = new();
        private readonly Label _roomEditorHint = new();
        private readonly Label _roomInventoryTitle = new();
        private readonly Label _roomCountLabel = new();
        private readonly Label _emptyRoomsLabel = new();

        public RoomsForm()
        {
            InitializeComponent();
            InitializeRoomPageChrome();
            cmbRoomNumber.DropDownStyle = ComboBoxStyle.DropDown;
            cmbRoomNumber.SelectedIndexChanged += cmbRoomNumber_SelectedIndexChanged;
            cmbFilterStatus.SelectedIndexChanged += (_, _) => ApplyRoomFilters();
            dgvRooms.SelectionChanged += dgvRooms_SelectionChanged;
            dgvRooms.SelectionChanged += (_, _) => UpdateRoomActionButtons();
            dgvRooms.CellPainting += dgvRooms_CellPainting;
            pnlHeaderRoomManagement.Paint += pnlHeaderRoomManagement_Paint;
            dgvRooms.RowsAdded += (_, __) => pnlHeaderRoomManagement.Invalidate();
            dgvRooms.RowsRemoved += (_, __) => pnlHeaderRoomManagement.Invalidate();
            dgvRooms.CellValueChanged += (_, __) => pnlHeaderRoomManagement.Invalidate();

            Nav.Wire(this);
            SetupSidebarHover();
            ApplyResponsiveLayout();
            Resize += (_, _) => ApplyResponsiveLayout();
            UpdateRoomActionButtons();
        }

        private void InitializeRoomPageChrome()
        {
            BackColor = Color.FromArgb(245, 247, 250);
            lblsubtitle.Text = "Add rooms, manage nightly rates and monitor availability.";

            _roomEditorCard.BackColor = Color.White;
            _roomEditorCard.BorderStyle = BorderStyle.FixedSingle;
            _roomInventoryCard.BackColor = Color.White;
            _roomInventoryCard.BorderStyle = BorderStyle.FixedSingle;

            _roomEditorTitle.Text = "Room Details";
            _roomEditorTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            _roomEditorTitle.ForeColor = Color.FromArgb(6, 40, 62);
            _roomEditorTitle.BackColor = Color.White;
            _roomEditorTitle.AutoSize = true;

            _roomEditorHint.Text = "Select a room below to edit it, or fill in these fields to add one.";
            _roomEditorHint.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            _roomEditorHint.ForeColor = Color.DimGray;
            _roomEditorHint.BackColor = Color.White;
            _roomEditorHint.AutoSize = true;

            _roomInventoryTitle.Text = "Room Inventory";
            _roomInventoryTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            _roomInventoryTitle.ForeColor = Color.FromArgb(6, 40, 62);
            _roomInventoryTitle.BackColor = Color.White;
            _roomInventoryTitle.AutoSize = true;

            _roomCountLabel.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            _roomCountLabel.ForeColor = Color.DimGray;
            _roomCountLabel.BackColor = Color.White;
            _roomCountLabel.TextAlign = ContentAlignment.MiddleRight;

            _emptyRoomsLabel.Text = "No rooms match the current search and status filter.";
            _emptyRoomsLabel.Font = new Font("Segoe UI", 11F, FontStyle.Regular);
            _emptyRoomsLabel.ForeColor = Color.DimGray;
            _emptyRoomsLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyRoomsLabel.BackColor = Color.White;
            _emptyRoomsLabel.Visible = false;

            Controls.Add(_roomEditorCard);
            Controls.Add(_roomInventoryCard);
            Controls.Add(_roomEditorTitle);
            Controls.Add(_roomEditorHint);
            Controls.Add(_roomInventoryTitle);
            Controls.Add(_roomCountLabel);
            Controls.Add(_emptyRoomsLabel);
            _roomEditorCard.SendToBack();
            _roomInventoryCard.SendToBack();

            lblroomnumber.Text = "Room number";
            lblroomtype.Text = "Room type";
            lblprice.Text = "Price per night (EGP)";
            lblstatus.Text = "Room status";
            lblsearch.Text = "Search";
            lblFilterStatus.Text = "Filter by status";
            foreach (Label label in new[]
            {
                lblroomnumber, lblroomtype, lblprice, lblstatus,
                lblsearch, lblFilterStatus
            })
            {
                label.BackColor = Color.White;
            }

            btnadd.Text = "Add Room";
            btnupdate.Text = "Update Room";
            btndelete.Text = "Remove Room";
            btnclear.Text = "New / Clear";

            foreach (Button button in new[] { btnadd, btnupdate, btndelete, btnclear })
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.UseVisualStyleBackColor = false;
                button.BackColor = Color.FromArgb(23, 107, 135);
                button.ForeColor = Color.White;
                button.Height = 42;
            }

            dgvRooms.EnableHeadersVisualStyles = false;
            dgvRooms.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(6, 40, 62);
            dgvRooms.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvRooms.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            dgvRooms.ColumnHeadersHeight = 38;
            dgvRooms.RowTemplate.Height = 34;
            dgvRooms.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            dgvRooms.DefaultCellStyle.SelectionBackColor = Color.FromArgb(220, 237, 248);
            dgvRooms.DefaultCellStyle.SelectionForeColor = Color.FromArgb(6, 40, 62);
            dgvRooms.GridColor = Color.FromArgb(220, 226, 232);
            dgvRooms.BorderStyle = BorderStyle.None;
            dgvRooms.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgvRooms.BackgroundColor = Color.White;
            dgvRooms.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvRooms.DefaultCellStyle.Padding = new Padding(6, 0, 4, 0);

            colRoomNumber.FillWeight = 110;
            colRoomType.FillWeight = 100;
            colPrice.FillWeight = 90;
            colStatus.FillWeight = 100;
        }


        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                dgvRooms.Rows.Clear();

                const string sql = @"
                    SELECT RoomNumber, RoomType, PricePerNight, Status
                    FROM dbo.Rooms
                    ORDER BY RoomNumber;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);

                connection.Open();

                const string releaseExpiredRoomsSql = @"
                    UPDATE dbo.Rooms
                    SET Status = N'Available'
                    WHERE Status = N'Reserved'
                      AND NOT EXISTS
                      (
                          SELECT 1
                          FROM dbo.Reservations AS r
                          WHERE r.RoomId = dbo.Rooms.RoomId
                            AND r.Status IN (N'Confirmed', N'Checked In')
                            AND r.CheckOutDate > CAST(SYSDATETIME() AS date)
                      );";

                using (var releaseCommand = new SqlCommand(releaseExpiredRoomsSql, connection))
                    releaseCommand.ExecuteNonQuery();

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        dgvRooms.Rows.Add(
                            reader["RoomNumber"],
                            reader["RoomType"],
                            reader["PricePerNight"],
                            reader["Status"]);
                    }
                }

                LoadRoomNumberOptions();
                ClearRoomSelection();
                ApplyRoomFilters();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load rooms: " + ex.Message);
            }
        }
        private void txtroomnumber_TextChanged(object sender, EventArgs e)
        {

        }

        private void cmbRoomNumber_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_isUpdatingSelection || cmbRoomNumber.SelectedIndex < 0)
                return;

            string selectedRoomNumber =
                Convert.ToString(cmbRoomNumber.SelectedItem) ?? string.Empty;

            foreach (DataGridViewRow row in dgvRooms.Rows)
            {
                if (row.IsNewRow || !row.Visible)
                    continue;

                string roomNumber =
                    Convert.ToString(row.Cells["colRoomNumber"].Value) ?? string.Empty;

                if (!string.Equals(roomNumber, selectedRoomNumber,
                    StringComparison.OrdinalIgnoreCase))
                    continue;

                _isUpdatingSelection = true;
                try
                {
                    dgvRooms.ClearSelection();
                    row.Selected = true;
                    dgvRooms.CurrentCell = row.Cells["colRoomNumber"];
                    PopulateRoomFields(row);
                }
                finally
                {
                    _isUpdatingSelection = false;
                }
                return;
            }
        }

        private void dgvRooms_SelectionChanged(object? sender, EventArgs e)
        {
            if (_isUpdatingSelection || dgvRooms.SelectedRows.Count == 0)
                return;

            DataGridViewRow row = dgvRooms.SelectedRows[0];
            if (row.IsNewRow || !row.Visible)
                return;

            _isUpdatingSelection = true;
            try
            {
                string roomNumber = Convert.ToString(
                    row.Cells["colRoomNumber"].Value) ?? string.Empty;

                int roomIndex = cmbRoomNumber.Items.IndexOf(roomNumber);
                if (roomIndex >= 0)
                    cmbRoomNumber.SelectedIndex = roomIndex;
                else
                    cmbRoomNumber.Text = roomNumber;

                PopulateRoomFields(row);
            }
            finally
            {
                _isUpdatingSelection = false;
            }
        }

        private void PopulateRoomFields(DataGridViewRow row)
        {
            cmbRoomType.Text = Convert.ToString(
                row.Cells["colRoomType"].Value) ?? string.Empty;
            txtPrice.Text = Convert.ToString(
                row.Cells["colPrice"].Value) ?? string.Empty;
            cmbStatus.Text = Convert.ToString(
                row.Cells["colStatus"].Value) ?? string.Empty;
        }

        private void LoadRoomNumberOptions()
        {
            try
            {
                cmbRoomNumber.BeginUpdate();
                cmbRoomNumber.Items.Clear();

                const string sql = @"
                    SELECT RoomNumber
                    FROM dbo.Rooms
                    ORDER BY RoomNumber;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);
                connection.Open();

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        cmbRoomNumber.Items.Add(
                            Convert.ToString(reader["RoomNumber"]) ?? string.Empty);
                    }
                }

                cmbRoomNumber.SelectedIndex = -1;
                cmbRoomNumber.Text = string.Empty;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load room numbers: " + ex.Message);
            }
            finally
            {
                cmbRoomNumber.EndUpdate();
            }
        }

        private void txtsearch_TextChanged(object sender, EventArgs e)
        {
            ApplyRoomFilters();
        }

        private void ApplyRoomFilters()
        {
            string search = txtSearch.Text.Trim();
            string selectedStatus = cmbFilterStatus.SelectedItem?.ToString() ?? "All";
            int totalRooms = 0;
            int visibleRooms = 0;
            DataGridViewRow? selectedRoom = dgvRooms.SelectedRows
                .Cast<DataGridViewRow>()
                .FirstOrDefault(row => !row.IsNewRow);

            if (selectedRoom is null && cmbRoomNumber.SelectedIndex >= 0)
            {
                string selectedNumber = Convert.ToString(cmbRoomNumber.SelectedItem) ?? string.Empty;
                selectedRoom = dgvRooms.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(row => !row.IsNewRow &&
                        string.Equals(
                            Convert.ToString(row.Cells["colRoomNumber"].Value),
                            selectedNumber,
                            StringComparison.OrdinalIgnoreCase));
            }

            _isUpdatingSelection = true;
            try
            {
                dgvRooms.ClearSelection();
                dgvRooms.CurrentCell = null;

                foreach (DataGridViewRow row in dgvRooms.Rows)
                {
                    if (row.IsNewRow)
                        continue;

                    totalRooms++;

                    bool matchesSearch = string.IsNullOrWhiteSpace(search);
                    if (!matchesSearch)
                    {
                        for (int i = 0; i < row.Cells.Count; i++)
                        {
                            string value = row.Cells[i].Value?.ToString() ?? string.Empty;
                            if (value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                matchesSearch = true;
                                break;
                            }
                        }
                    }

                    string roomStatus = Convert.ToString(
                        row.Cells["colStatus"].Value) ?? string.Empty;
                    bool matchesStatus = selectedStatus == "All" ||
                        string.Equals(roomStatus, selectedStatus,
                            StringComparison.OrdinalIgnoreCase);

                    row.Visible = matchesSearch && matchesStatus;
                    if (row.Visible)
                        visibleRooms++;
                }

                if (selectedRoom is not null)
                {
                    if (selectedRoom.Visible)
                    {
                        selectedRoom.Selected = true;
                        dgvRooms.CurrentCell = selectedRoom.Cells["colRoomNumber"];
                    }
                    else
                    {
                        ClearRoomDetailsFields();
                    }
                }

                _roomCountLabel.Text = $"Showing {visibleRooms} of {totalRooms} rooms";
                _emptyRoomsLabel.Visible = visibleRooms == 0;
                PositionEmptyRoomsMessage();
                UpdateRoomActionButtons();
                pnlHeaderRoomManagement.Invalidate();
            }
            finally
            {
                _isUpdatingSelection = false;
            }
        }

        private void btnadd_Click(object sender, EventArgs e)
        {
            string roomNumber = cmbRoomNumber.Text.Trim();
            string roomType = cmbRoomType.Text.Trim();
            string status = cmbStatus.Text.Trim();

            if (roomNumber == "" || roomType == "" ||
                txtPrice.Text.Trim() == "" || status == "")
            {
                MessageBox.Show("Please fill in all fields.");
                return;
            }

            if (!decimal.TryParse(txtPrice.Text.Trim(), out decimal roomPrice) ||
                roomPrice <= 0)
            {
                MessageBox.Show("Please enter a valid price.");
                return;
            }

            try
            {
                const string sql = @"
            INSERT INTO dbo.Rooms
                (RoomNumber, RoomType, PricePerNight, Status)
            VALUES
                (@RoomNumber, @RoomType, @PricePerNight, @Status);";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);

                command.Parameters.AddWithValue("@RoomNumber", roomNumber);
                command.Parameters.AddWithValue("@RoomType", roomType);
                command.Parameters.AddWithValue("@PricePerNight", roomPrice);
                command.Parameters.AddWithValue("@Status", status);

                connection.Open();
                command.ExecuteNonQuery();

                dgvRooms.Rows.Add(roomNumber, roomType, roomPrice, status);
                LoadRoomNumberOptions();
                txtSearch.Clear();
                cmbFilterStatus.SelectedIndex = 0;
                cmbRoomNumber.SelectedItem = roomNumber;
                ApplyRoomFilters();
                pnlHeaderRoomManagement.Invalidate();
                MessageBox.Show("Room added to the database.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add the room: " + ex.Message);
            }
        }

        private void btnupdate_Click(object sender, EventArgs e)
        {
            if (dgvRooms.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a room from the table first.");
                return;
            }

            DataGridViewRow row = dgvRooms.SelectedRows[0];
            string oldRoomNumber =
                Convert.ToString(row.Cells["colRoomNumber"].Value) ?? "";

            string roomNumber = cmbRoomNumber.Text.Trim();
            string roomType = cmbRoomType.Text.Trim();
            string status = cmbStatus.Text.Trim();

            if (roomNumber == "" || roomType == "" ||
                txtPrice.Text.Trim() == "" || status == "")
            {
                MessageBox.Show("Please fill in all fields.");
                return;
            }

            if (!decimal.TryParse(txtPrice.Text.Trim(), out decimal roomPrice) ||
                roomPrice <= 0)
            {
                MessageBox.Show("Please enter a valid price.");
                return;
            }

            try
            {
                const string sql = @"
            UPDATE dbo.Rooms
            SET RoomNumber = @RoomNumber,
                RoomType = @RoomType,
                PricePerNight = @PricePerNight,
                Status = @Status
            WHERE RoomNumber = @OldRoomNumber;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);

                command.Parameters.AddWithValue("@RoomNumber", roomNumber);
                command.Parameters.AddWithValue("@RoomType", roomType);
                command.Parameters.AddWithValue("@PricePerNight", roomPrice);
                command.Parameters.AddWithValue("@Status", status);
                command.Parameters.AddWithValue("@OldRoomNumber", oldRoomNumber);

                connection.Open();
                using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);

                if (string.Equals(status, "Available", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(status, "Maintenance", StringComparison.OrdinalIgnoreCase))
                {
                    const string activeReservationSql = @"
                        SELECT COUNT(1)
                        FROM dbo.Rooms AS room WITH (UPDLOCK, HOLDLOCK)
                        INNER JOIN dbo.Reservations AS reservation WITH (UPDLOCK, HOLDLOCK)
                            ON reservation.RoomId = room.RoomId
                        WHERE room.RoomNumber = @RoomNumber
                          AND reservation.Status IN (N'Confirmed', N'Checked In')
                          AND reservation.CheckOutDate > CAST(SYSDATETIME() AS date);";

                    using var activeReservationCommand =
                        new SqlCommand(activeReservationSql, connection, transaction);
                    activeReservationCommand.Parameters.AddWithValue("@RoomNumber", oldRoomNumber);

                    if (Convert.ToInt32(activeReservationCommand.ExecuteScalar()) > 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show(
                            "This room has an active reservation. Update or cancel the reservation before marking the room Available or under Maintenance.");
                        return;
                    }
                }

                command.Transaction = transaction;
                int updatedRows = command.ExecuteNonQuery();

                if (updatedRows == 0)
                {
                    transaction.Rollback();
                    MessageBox.Show("The room was not found in the database.");
                    return;
                }

                transaction.Commit();

                row.Cells["colRoomNumber"].Value = roomNumber;
                row.Cells["colRoomType"].Value = roomType;
                row.Cells["colPrice"].Value = roomPrice;
                row.Cells["colStatus"].Value = status;

                LoadRoomNumberOptions();
                cmbRoomNumber.SelectedItem = roomNumber;
                ApplyRoomFilters();
                pnlHeaderRoomManagement.Invalidate();
                MessageBox.Show("Room updated in the database.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the room: " + ex.Message);
            }
        }
        private void btndelete_Click(object sender, EventArgs e)
        {
            if (dgvRooms.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a room to delete.");
                return;
            }

            DataGridViewRow selectedRow = dgvRooms.SelectedRows[0];
            string roomNumber = Convert.ToString(
                selectedRow.Cells["colRoomNumber"].Value) ?? string.Empty;

            DialogResult result = MessageBox.Show(
                $"Permanently delete room {roomNumber} from the database?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (result != DialogResult.Yes)
                return;

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);

                const string reservationHistorySql = @"
                    SELECT COUNT(1)
                    FROM dbo.Reservations AS reservation WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Rooms AS room WITH (UPDLOCK, HOLDLOCK)
                        ON room.RoomId = reservation.RoomId
                    WHERE room.RoomNumber = @RoomNumber;";

                using (var historyCommand = new SqlCommand(
                    reservationHistorySql, connection, transaction))
                {
                    historyCommand.Parameters.AddWithValue("@RoomNumber", roomNumber);
                    if (Convert.ToInt32(historyCommand.ExecuteScalar()) > 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show(
                            "This room has reservation history and cannot be permanently deleted. Set its status to Maintenance to remove it from use while keeping the history.");
                        return;
                    }
                }

                const string sql =
                    "DELETE FROM dbo.Rooms WHERE RoomNumber = @RoomNumber;";

                using var command = new SqlCommand(sql, connection, transaction);
                command.Parameters.AddWithValue("@RoomNumber", roomNumber);

                int deletedRows = command.ExecuteNonQuery();

                if (deletedRows == 0)
                {
                    transaction.Rollback();
                    MessageBox.Show("The room was not found in the database.");
                    return;
                }

                transaction.Commit();

                dgvRooms.Rows.Remove(selectedRow);
                LoadRoomNumberOptions();
                ClearRoomSelection();
                ApplyRoomFilters();
                pnlHeaderRoomManagement.Invalidate();
                MessageBox.Show("Room deleted from the database.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete the room: " + ex.Message);
            }
        }
        private void btnclear_Click(object sender, EventArgs e)
        {
            ClearRoomSelection();
        }

        private void ClearRoomSelection()
        {
            _isUpdatingSelection = true;
            try
            {
                ClearRoomDetailsFields();
                dgvRooms.CurrentCell = null;
                dgvRooms.ClearSelection();
            }
            finally
            {
                _isUpdatingSelection = false;
            }

            UpdateRoomActionButtons();
        }

        private void ClearRoomDetailsFields()
        {
            cmbRoomNumber.SelectedIndex = -1;
            cmbRoomNumber.Text = string.Empty;
            cmbRoomType.SelectedIndex = -1;
            txtPrice.Clear();
            cmbStatus.SelectedIndex = -1;
        }

        private void UpdateRoomActionButtons()
        {
            bool hasSelectedRoom = dgvRooms.SelectedRows
                .Cast<DataGridViewRow>()
                .Any(row => !row.IsNewRow && row.Visible);

            btnupdate.Enabled = hasSelectedRoom;
            btndelete.Enabled = hasSelectedRoom;

            btnupdate.BackColor = hasSelectedRoom
                ? Color.FromArgb(23, 107, 135)
                : Color.FromArgb(170, 184, 193);
            btndelete.BackColor = hasSelectedRoom
                ? Color.FromArgb(23, 107, 135)
                : Color.FromArgb(170, 184, 193);
        }

        private void PositionEmptyRoomsMessage()
        {
            _emptyRoomsLabel.SetBounds(
                dgvRooms.Left + 2,
                dgvRooms.Top + dgvRooms.ColumnHeadersHeight,
                Math.Max(0, dgvRooms.Width - 4),
                Math.Max(0, dgvRooms.Height - dgvRooms.ColumnHeadersHeight - 2));
            _emptyRoomsLabel.BringToFront();
        }

        private void lblTitle_Click(object sender, EventArgs e)
        {

        }

        private void lblstatus_Click(object sender, EventArgs e)
        {

        }

        private void pnlsidebar_Paint(object sender, PaintEventArgs e)
        {

        }

        // =====================================
        // SIDEBAR HOVER & ACTIVE PAGE
        // =====================================

        private readonly Color normalColor = Color.FromArgb(6, 40, 62);
        private readonly Color hoverColor = Color.FromArgb(20, 65, 90);
        private readonly Color activeColor = Color.FromArgb(30, 83, 115);
        private readonly Color pressedColor = Color.FromArgb(3, 28, 45);

        private void dgvRooms_CellPainting(
    object? sender,
    DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colStatus.Index)
                return;

            e.PaintBackground(e.CellBounds, true);

            string status = e.FormattedValue?.ToString() ?? "";

            Color background = status.ToLowerInvariant() switch
            {
                "available" => Color.FromArgb(220, 243, 228),
                "occupied" => Color.FromArgb(255, 225, 225),
                "reserved" => Color.FromArgb(255, 241, 204),
                "maintenance" => Color.FromArgb(235, 235, 235),
                _ => Color.FromArgb(232, 238, 245)
            };

            Color foreground = status.ToLowerInvariant() switch
            {
                "available" => Color.DarkGreen,
                "occupied" => Color.DarkRed,
                "reserved" => Color.DarkGoldenrod,
                "maintenance" => Color.DimGray,
                _ => Color.DarkBlue
            };

            int width = Math.Max(1, Math.Min(130, e.CellBounds.Width - 16));
            int height = Math.Max(1, Math.Min(26, e.CellBounds.Height - 6));

            Rectangle badge = new Rectangle(
                e.CellBounds.Left + (e.CellBounds.Width - width) / 2,
                e.CellBounds.Top + (e.CellBounds.Height - height) / 2,
                width,
                height);

            using (SolidBrush bgBrush = new SolidBrush(background))
                e.Graphics.FillRectangle(bgBrush, badge);

            using (SolidBrush textBrush = new SolidBrush(foreground))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;

                e.Graphics.DrawString(
                    status,
                    e.CellStyle.Font ?? this.Font,
                    textBrush,
                    badge,
                    format);
            }

            e.Paint(e.CellBounds, DataGridViewPaintParts.Border);
            e.Handled = true;
        }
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
            return AppPage.Rooms;
        }
        private void pnlHeaderRoomManagement_Paint(
    object? sender, PaintEventArgs e)
        {
            int CountStatus(string status) =>
                dgvRooms.Rows.Cast<DataGridViewRow>().Count(row =>
                    !row.IsNewRow &&
                    string.Equals(
                        row.Cells["colStatus"].Value?.ToString(),
                        status,
                        StringComparison.OrdinalIgnoreCase));

            var items = new[]
            {
        (Name: "Available", Count: CountStatus("Available"), Color: Color.MediumSeaGreen),
        (Name: "Occupied", Count: CountStatus("Occupied"), Color: Color.IndianRed),
        (Name: "Reserved", Count: CountStatus("Reserved"), Color: Color.Goldenrod),
        (Name: "Maintenance", Count: CountStatus("Maintenance"), Color: Color.Silver)
    };

            int total = items.Sum(item => item.Count);
            int occupied = items[1].Count;

            int summaryWidth = Math.Min(
                430, pnlHeaderRoomManagement.ClientSize.Width - 455);

            if (summaryWidth < 230)
                return;

            int x = pnlHeaderRoomManagement.ClientSize.Width - summaryWidth - 20;
            var g = e.Graphics;
            g.SmoothingMode =
                System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            using var titleFont = new Font("Segoe UI", 10, FontStyle.Bold);
            using var textFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);

            g.DrawString("ROOM SUMMARY", titleFont, Brushes.White, x, 12);

            for (int i = 0; i < items.Length; i++)
            {
                int itemX = x + (i % 2) * (summaryWidth / 2);
                int itemY = 40 + (i / 2) * 23;

                using var dot = new SolidBrush(items[i].Color);
                g.FillEllipse(dot, itemX, itemY + 3, 10, 10);
                g.DrawString(
                    $"{items[i].Name}: {items[i].Count}",
                    textFont, Brushes.White, itemX + 15, itemY);
            }

            int barY = 90;
            int barHeight = 12;

            using var track = new SolidBrush(Color.FromArgb(60, Color.White));
            g.FillRectangle(track, x, barY, summaryWidth, barHeight);

            if (total > 0)
            {
                int drawn = 0;

                for (int i = 0; i < items.Length; i++)
                {
                    int width = i == items.Length - 1
                        ? summaryWidth - drawn
                        : summaryWidth * items[i].Count / total;

                    if (width > 0)
                    {
                        using var segment = new SolidBrush(items[i].Color);
                        g.FillRectangle(segment, x + drawn, barY, width, barHeight);
                        drawn += width;
                    }
                }
            }

            int occupancy = total == 0 ? 0 : occupied * 100 / total;
            g.DrawString($"Occupancy: {occupancy}%", textFont, Brushes.White, x, 105);
        }
        private void ApplyResponsiveLayout()
        {
            this.MinimumSize = new Size(1100, 750);
            this.StartPosition = FormStartPosition.CenterScreen;

            pnlsidebar.Dock = DockStyle.Left;
            pnlsidebar.Width = 400;

            int contentLeft = pnlsidebar.Right + 22;
            int contentWidth = Math.Max(400, ClientSize.Width - contentLeft - 22);
            int headerHeight = 140;
            int top = headerHeight + 18;
            bool compact = contentWidth < 1120;

            pnlHeaderRoomManagement.SetBounds(
                pnlsidebar.Right, 0, ClientSize.Width - pnlsidebar.Right, headerHeight);
            pnlHeaderRoomManagement.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            int editorHeight = compact ? 244 : 194;
            _roomEditorCard.SetBounds(contentLeft, top, contentWidth, editorHeight);
            _roomEditorCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _roomEditorTitle.Location = new Point(contentLeft + 20, top + 12);
            _roomEditorHint.Location = new Point(
                Math.Max(contentLeft + 190, _roomEditorTitle.Right + 18), top + 17);

            int innerLeft = contentLeft + 20;
            int innerWidth = contentWidth - 40;
            int fieldGap = compact ? 18 : 20;
            int fieldColumns = compact ? 2 : 4;
            int fieldWidth = (innerWidth - fieldGap * (fieldColumns - 1)) / fieldColumns;

            Control[] labels = { lblroomnumber, lblroomtype, lblprice, lblstatus };
            Control[] inputs = { cmbRoomNumber, cmbRoomType, txtPrice, cmbStatus };
            for (int i = 0; i < labels.Length; i++)
            {
                int row = compact ? i / 2 : 0;
                int column = compact ? i % 2 : i;
                int x = innerLeft + column * (fieldWidth + fieldGap);
                int labelY = top + (compact ? 49 + row * 61 : 49);
                int inputY = labelY + 23;

                labels[i].Location = new Point(x, labelY);
                inputs[i].SetBounds(x, inputY, fieldWidth, 32);
                labels[i].Anchor = AnchorStyles.Top | AnchorStyles.Left;
                inputs[i].Anchor = AnchorStyles.Top | AnchorStyles.Left;
            }

            int buttonY = top + (compact ? 184 : 132);
            int buttonGap = 12;
            int buttonWidth = (innerWidth - buttonGap * 3) / 4;
            Button[] buttons = { btnadd, btnupdate, btndelete, btnclear };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].SetBounds(
                    innerLeft + i * (buttonWidth + buttonGap),
                    buttonY,
                    buttonWidth,
                    42);
                buttons[i].Anchor = AnchorStyles.Top | AnchorStyles.Left;
            }

            int inventoryTop = top + editorHeight + 14;
            int inventoryHeight = Math.Max(220, ClientSize.Height - inventoryTop - 20);
            _roomInventoryCard.SetBounds(contentLeft, inventoryTop, contentWidth, inventoryHeight);
            _roomInventoryCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _roomInventoryTitle.Location = new Point(contentLeft + 20, inventoryTop + 12);
            _roomCountLabel.SetBounds(
                contentLeft + contentWidth - 260,
                inventoryTop + 12,
                240,
                26);
            _roomCountLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            int toolsY = inventoryTop + 48;
            lblsearch.Location = new Point(contentLeft + 20, toolsY + 5);
            int searchWidth = Math.Min(330, Math.Max(170, innerWidth / 4));
            txtSearch.SetBounds(contentLeft + 102, toolsY, searchWidth, 30);
            lblFilterStatus.Location = new Point(contentLeft + 125 + searchWidth, toolsY + 5);
            cmbFilterStatus.SetBounds(contentLeft + 255 + searchWidth, toolsY, 205, 30);

            int gridTop = inventoryTop + 88;
            dgvRooms.SetBounds(
                contentLeft + 20,
                gridTop,
                contentWidth - 40,
                Math.Max(120, inventoryHeight - 104));
            dgvRooms.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvRooms.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            PositionEmptyRoomsMessage();

            lblsearch.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            txtSearch.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lblFilterStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            cmbFilterStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        }


    }
}
