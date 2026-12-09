
using HotelSystem.Core;
using HotelSystem.Network;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Transactions;
using System.Windows.Forms;

namespace HotelSystem
{
    public partial class ReservationForm : Form
    {
        private bool _updatingReservationDates;
        private bool _loadingReservation;
        private bool _loadingReservations;
        private int? _editingReservationId;

        public ReservationForm()
        {
            InitializeComponent();

            dtpFrom.MinDate = DateTime.Today;
            dtpFrom.Value = DateTime.Today;
            dtpTo.MinDate = DateTime.Today.AddDays(1);
            dtpTo.Value = DateTime.Today.AddDays(1);

            Nav.Wire(this);
            btnConfirmReg.Click += btnConfirmReg_Click;
            btnUpdateReservation.Click += btnUpdateReservation_Click;
            btnCancel.Click += btnCancel_Click;
            btnCancelReservation.Click += btnCancelReservation_Click;
            btnCheckIn.Click += btnCheckIn_Click;
            btnCheckOut.Click += btnCheckOut_Click;
            dgvReservations.SelectionChanged += dgvReservations_SelectionChanged;
            cmbRooms.SelectedIndexChanged += cmbRooms_SelectedIndexChanged;
            cmbAdults.SelectedIndexChanged += (_, _) =>
            {
                if (!_loadingReservation && !_editingReservationId.HasValue)
                    textBox1.Clear();
            };
            dtpFrom.ValueChanged += ReservationDatesChanged;
            dtpTo.ValueChanged += ReservationDatesChanged;
            cmbAdults.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRooms.DropDownStyle = ComboBoxStyle.DropDownList;
            txtRoomType.ReadOnly = true;
            txtTotalAmount.ReadOnly = true;
            LoadCustomers();
            LoadAvailableRooms();
            LoadReservations();
            SetupSidebarHover();
            ApplyResponsiveLayout();
        }

        private void LoadCustomers()
        {
            try
            {
                const string sql = @"
                    SELECT CustomerId, FullName
                    FROM dbo.Customers
                    ORDER BY FullName;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var adapter = new SqlDataAdapter(sql, connection);
                var customers = new DataTable();
                adapter.Fill(customers);

                cmbAdults.DataSource = customers;
                cmbAdults.DisplayMember = "FullName";
                cmbAdults.ValueMember = "CustomerId";
                cmbAdults.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load customers: " + ex.Message);
            }
        }

        private void LoadAvailableRooms()
        {
            DateTime checkIn = dtpFrom.Value.Date;
            DateTime checkOut = dtpTo.Value.Date;

            if (checkIn >= checkOut)
            {
                cmbRooms.DataSource = null;
                cmbRooms.Text = string.Empty;
                txtRoomType.Clear();
                return;
            }

            try
            {
                const string sql = @"
                    SELECT rm.RoomId, rm.RoomNumber, rm.RoomType, rm.PricePerNight
                    FROM dbo.Rooms AS rm
                    WHERE rm.Status IN (N'Available', N'Reserved', N'Occupied')
                      AND NOT EXISTS
                      (
                          SELECT 1
                          FROM dbo.Reservations AS r
                          WHERE r.RoomId = rm.RoomId
                            AND r.Status NOT IN (N'Cancelled', N'Checked Out')
                            AND (@ExcludeReservationId IS NULL OR r.ReservationId <> @ExcludeReservationId)
                            AND @CheckInDate < r.CheckOutDate
                            AND @CheckOutDate > r.CheckInDate
                      )
                    ORDER BY rm.RoomNumber;";

                using var connection = new SqlConnection(Db.ConnectionString);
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

                using var adapter = new SqlDataAdapter(sql, connection);
                adapter.SelectCommand.Parameters.Add("@CheckInDate", SqlDbType.Date).Value = checkIn;
                adapter.SelectCommand.Parameters.Add("@CheckOutDate", SqlDbType.Date).Value = checkOut;
                adapter.SelectCommand.Parameters.Add("@ExcludeReservationId", SqlDbType.Int).Value =
                    (object?)_editingReservationId ?? DBNull.Value;
                var rooms = new DataTable();
                adapter.Fill(rooms);

                rooms.Columns.Add("DisplayText", typeof(string));
                foreach (DataRow room in rooms.Rows)
                {
                    room["DisplayText"] =
                        $"{room["RoomNumber"]} - {room["RoomType"]}";
                }

                cmbRooms.DataSource = rooms;
                cmbRooms.DisplayMember = "DisplayText";
                cmbRooms.ValueMember = "RoomId";
                cmbRooms.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load available rooms: " + ex.Message);
            }
        }

        private void ReservationDatesChanged(object? sender, EventArgs e)
        {
            if (_updatingReservationDates || _loadingReservation)
                return;

            _updatingReservationDates = true;
            try
            {
                DateTime earliestCheckOut = dtpFrom.Value.Date.AddDays(1);
                dtpTo.MinDate = earliestCheckOut;

                if (dtpTo.Value.Date < earliestCheckOut)
                    dtpTo.Value = earliestCheckOut;
            }
            finally
            {
                _updatingReservationDates = false;
            }

            int? previousRoomId = int.TryParse(
                Convert.ToString(cmbRooms.SelectedValue), out int selectedRoomId)
                ? selectedRoomId
                : null;
            cmbRooms.SelectedIndex = -1;
            txtRoomType.Clear();
            txtTotalAmount.Clear();
            if (!_editingReservationId.HasValue)
                textBox1.Clear();
            LoadAvailableRooms();
            if (previousRoomId.HasValue &&
                cmbRooms.Items.Cast<object>().Any(item =>
                    item is DataRowView row &&
                    Convert.ToInt32(row["RoomId"]) == previousRoomId.Value))
            {
                cmbRooms.SelectedValue = previousRoomId.Value;
            }
        }

        private void LoadReservations()
        {
            _loadingReservations = true;
            try
            {
                dgvReservations.Rows.Clear();

                const string sql = @"
                    SELECT r.ReservationId,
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

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);
                connection.Open();

                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    AddReservation(
                        Convert.ToInt32(reader["ReservationId"]),
                        Convert.ToString(reader["FullName"]) ?? "",
                        Convert.ToString(reader["RoomNumber"]) ?? "",
                        Convert.ToDateTime(reader["CheckInDate"]).ToString("dd/MM/yyyy"),
                        Convert.ToDateTime(reader["CheckOutDate"]).ToString("dd/MM/yyyy"),
                        Convert.ToString(reader["Status"]) ?? "");
                }

                dgvReservations.ClearSelection();
                dgvReservations.CurrentCell = null;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load reservations: " + ex.Message);
            }
            finally
            {
                _loadingReservations = false;
            }

            UpdateCancelReservationButton();
        }

        private void AddReservation(
            int reservationId,
            string customer,
            string room,
            string checkIn,
            string checkOut,
            string status)
        {
            int rowIndex = dgvReservations.Rows.Add(
                ReservationCode.Format(reservationId),
                customer,
                room,
                checkIn,
                checkOut,
                status);
            dgvReservations.Rows[rowIndex].Tag = reservationId;
        }

        private void dgvReservations_SelectionChanged(object? sender, EventArgs e)
        {
            if (_loadingReservations)
                return;

            UpdateCancelReservationButton();

            if (dgvReservations.SelectedRows.Count == 0)
            {
                ResetReservationEditor(clearGridSelection: false);
                return;
            }

            LoadSelectedReservationForEditing();
        }

        private void LoadSelectedReservationForEditing()
        {
            if (dgvReservations.SelectedRows.Count == 0 ||
                dgvReservations.SelectedRows[0].Tag is not int reservationId)
            {
                ResetReservationEditor(clearGridSelection: false);
                return;
            }

            try
            {
                const string sql = @"
                    SELECT CustomerId, RoomId, CheckInDate, CheckOutDate, Status
                    FROM dbo.Reservations
                    WHERE ReservationId = @ReservationId;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);
                command.Parameters.AddWithValue("@ReservationId", reservationId);
                connection.Open();

                using var reader = command.ExecuteReader();
                if (!reader.Read() || !string.Equals(
                    Convert.ToString(reader["Status"]),
                    "Confirmed",
                    StringComparison.OrdinalIgnoreCase))
                {
                    ResetReservationEditor(clearGridSelection: false);
                    return;
                }

                int customerId = Convert.ToInt32(reader["CustomerId"]);
                int roomId = Convert.ToInt32(reader["RoomId"]);
                DateTime checkIn = Convert.ToDateTime(reader["CheckInDate"]).Date;
                DateTime checkOut = Convert.ToDateTime(reader["CheckOutDate"]).Date;
                reader.Close();
                _editingReservationId = reservationId;

                _loadingReservation = true;
                try
                {
                    dtpFrom.MinDate = checkIn < DateTime.Today ? checkIn : DateTime.Today;
                    dtpFrom.Value = checkIn;
                    dtpTo.MinDate = checkIn.AddDays(1);
                    dtpTo.Value = checkOut;
                    textBox1.Text = ReservationCode.Format(reservationId);
                }
                finally
                {
                    _loadingReservation = false;
                }

                LoadAvailableRooms();
                cmbAdults.SelectedValue = customerId;
                cmbRooms.SelectedValue = roomId;
                btnConfirmReg.Enabled = false;
                btnUpdateReservation.Enabled = true;
            }
            catch (Exception ex)
            {
                ResetReservationEditor(clearGridSelection: false);
                MessageBox.Show("Could not load the selected reservation: " + ex.Message);
            }
        }

        private void ResetReservationEditor(bool clearGridSelection)
        {
            bool wasLoadingReservations = _loadingReservations;
            _loadingReservation = true;
            if (clearGridSelection)
                _loadingReservations = true;

            try
            {
                _editingReservationId = null;
                btnConfirmReg.Enabled = true;
                btnUpdateReservation.Enabled = false;
                cmbAdults.SelectedIndex = -1;
                cmbRooms.SelectedIndex = -1;
                txtRoomType.Clear();
                txtTotalAmount.Clear();
                textBox1.Clear();

                dtpFrom.MinDate = DateTime.Today;
                dtpFrom.Value = DateTime.Today;
                dtpTo.MinDate = DateTime.Today.AddDays(1);
                dtpTo.Value = DateTime.Today.AddDays(1);

                if (clearGridSelection)
                {
                    dgvReservations.ClearSelection();
                    dgvReservations.CurrentCell = null;
                }
            }
            finally
            {
                _loadingReservation = false;
                _loadingReservations = wasLoadingReservations;
            }

            LoadAvailableRooms();
            UpdateCancelReservationButton();
        }

        private void UpdateCancelReservationButton()
        {
            if (dgvReservations.SelectedRows.Count == 0)
            {
                btnCancelReservation.Enabled = false;
                btnCheckIn.Enabled = false;
                btnCheckOut.Enabled = false;
                btnUpdateReservation.Enabled = false;
                if (!_editingReservationId.HasValue)
                    btnConfirmReg.Enabled = true;
                return;
            }

            string status = Convert.ToString(
                dgvReservations.SelectedRows[0].Cells["colStatus"].Value) ?? string.Empty;
            bool isConfirmed = string.Equals(
                status, "Confirmed", StringComparison.OrdinalIgnoreCase);
            string checkInText = Convert.ToString(
                dgvReservations.SelectedRows[0].Cells["colCheckIn"].Value) ?? string.Empty;
            string checkOutText = Convert.ToString(
                dgvReservations.SelectedRows[0].Cells["colCheckOut"].Value) ?? string.Empty;
            bool checkInDateValid = DateTime.TryParseExact(
                checkInText,
                "dd/MM/yyyy",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out DateTime checkInDate);
            bool checkOutDateValid = DateTime.TryParseExact(
                checkOutText,
                "dd/MM/yyyy",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out DateTime checkOutDate);

            btnCancelReservation.Enabled = isConfirmed;
            btnUpdateReservation.Enabled = isConfirmed;
            btnConfirmReg.Enabled = !_editingReservationId.HasValue;
            btnCheckIn.Enabled = string.Equals(
                    status, "Confirmed", StringComparison.OrdinalIgnoreCase) &&
                checkInDateValid && checkOutDateValid &&
                checkInDate.Date <= DateTime.Today && checkOutDate.Date > DateTime.Today;
            btnCheckOut.Enabled = string.Equals(
                status, "Checked In", StringComparison.OrdinalIgnoreCase);
        }

        private void btnCancelReservation_Click(object? sender, EventArgs e)
        {
            if (dgvReservations.SelectedRows.Count == 0 ||
                dgvReservations.SelectedRows[0].Tag is not int reservationId)
            {
                MessageBox.Show("Select a reservation from the list first.");
                return;
            }

            DataGridViewRow selectedRow = dgvReservations.SelectedRows[0];
            string reservationCode = Convert.ToString(
                selectedRow.Cells["colResID"].Value) ?? ReservationCode.Format(reservationId);

            DialogResult answer = MessageBox.Show(
                $"Cancel reservation {reservationCode}?\nAny recorded payments will remain in payment history.",
                "Cancel Reservation",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (answer != DialogResult.Yes)
                return;

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();

                const string cancelSql = @"
                    UPDATE dbo.Reservations
                    SET Status = N'Cancelled'
                    WHERE ReservationId = @ReservationId
                      AND Status = N'Confirmed';";

                using (var cancelCommand = new SqlCommand(
                    cancelSql, connection, transaction))
                {
                    cancelCommand.Parameters.AddWithValue("@ReservationId", reservationId);

                    if (cancelCommand.ExecuteNonQuery() == 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("Only a confirmed reservation can be cancelled.");
                        LoadReservations();
                        ResetReservationEditor(clearGridSelection: false);
                        return;
                    }
                }

                const string releaseRoomSql = @"
                    UPDATE room
                    SET Status = N'Available'
                    FROM dbo.Rooms AS room
                    WHERE room.RoomId =
                    (
                        SELECT RoomId
                        FROM dbo.Reservations
                        WHERE ReservationId = @ReservationId
                    )
                      AND room.Status = N'Reserved'
                      AND NOT EXISTS
                      (
                          SELECT 1
                          FROM dbo.Reservations AS otherReservation
                          WHERE otherReservation.RoomId = room.RoomId
                            AND otherReservation.ReservationId <> @ReservationId
                            AND otherReservation.Status IN (N'Confirmed', N'Checked In')
                            AND otherReservation.CheckOutDate > CAST(SYSDATETIME() AS date)
                      );";

                using (var releaseCommand = new SqlCommand(
                    releaseRoomSql, connection, transaction))
                {
                    releaseCommand.Parameters.AddWithValue("@ReservationId", reservationId);
                    releaseCommand.ExecuteNonQuery();
                }

                transaction.Commit();
                LoadReservations();
                ResetReservationEditor(clearGridSelection: false);
                MessageBox.Show("Reservation cancelled successfully.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not cancel the reservation: " + ex.Message);
            }
        }

        private void btnCheckIn_Click(object? sender, EventArgs e)
        {
            if (dgvReservations.SelectedRows.Count == 0 ||
                dgvReservations.SelectedRows[0].Tag is not int reservationId)
            {
                MessageBox.Show("Select a reservation from the list first.");
                return;
            }

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();

                const string checkInSql = @"
                    UPDATE dbo.Reservations
                    SET Status = N'Checked In'
                    OUTPUT INSERTED.RoomId
                    WHERE ReservationId = @ReservationId
                      AND Status = N'Confirmed'
                      AND CheckInDate <= CAST(SYSDATETIME() AS date)
                      AND CheckOutDate > CAST(SYSDATETIME() AS date);";

                int roomId;
                using (var command = new SqlCommand(checkInSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@ReservationId", reservationId);
                    object? result = command.ExecuteScalar();
                    if (result == null || result == DBNull.Value)
                    {
                        transaction.Rollback();
                        MessageBox.Show("Check-in is available on or after the reservation start date, before check-out.");
                        LoadReservations();
                        ResetReservationEditor(clearGridSelection: false);
                        return;
                    }
                    roomId = Convert.ToInt32(result);
                }

                const string occupyRoomSql = @"
                    UPDATE dbo.Rooms
                    SET Status = N'Occupied'
                    WHERE RoomId = @RoomId
                      AND Status IN (N'Available', N'Reserved');";

                using (var command = new SqlCommand(occupyRoomSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@RoomId", roomId);
                    if (command.ExecuteNonQuery() == 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("The room could not be marked as occupied. Check its current status.");
                        LoadReservations();
                        ResetReservationEditor(clearGridSelection: false);
                        return;
                    }
                }

                transaction.Commit();
                LoadReservations();
                ResetReservationEditor(clearGridSelection: false);
                MessageBox.Show("Guest checked in successfully.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not check in the guest: " + ex.Message);
            }
        }

        private void btnCheckOut_Click(object? sender, EventArgs e)
        {
            if (dgvReservations.SelectedRows.Count == 0 ||
                dgvReservations.SelectedRows[0].Tag is not int reservationId)
            {
                MessageBox.Show("Select a reservation from the list first.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                "Check out the guest for the selected reservation?",
                "Check Out",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
                return;

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();

                const string checkOutSql = @"
                    UPDATE dbo.Reservations
                    SET Status = N'Checked Out'
                    OUTPUT INSERTED.RoomId
                    WHERE ReservationId = @ReservationId
                      AND Status = N'Checked In';";

                int roomId;
                using (var command = new SqlCommand(checkOutSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@ReservationId", reservationId);
                    object? result = command.ExecuteScalar();
                    if (result == null || result == DBNull.Value)
                    {
                        transaction.Rollback();
                        MessageBox.Show("This reservation is not currently checked in.");
                        LoadReservations();
                        ResetReservationEditor(clearGridSelection: false);
                        return;
                    }
                    roomId = Convert.ToInt32(result);
                }

                const string releaseRoomSql = @"
                    UPDATE dbo.Rooms
                    SET Status = CASE
                        WHEN EXISTS
                        (
                            SELECT 1
                            FROM dbo.Reservations AS r
                            WHERE r.RoomId = dbo.Rooms.RoomId
                              AND r.Status = N'Confirmed'
                              AND r.CheckOutDate > CAST(SYSDATETIME() AS date)
                        ) THEN N'Reserved'
                        ELSE N'Available'
                    END
                    WHERE RoomId = @RoomId
                      AND Status = N'Occupied';";

                using (var command = new SqlCommand(releaseRoomSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@RoomId", roomId);
                    if (command.ExecuteNonQuery() == 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("The room could not be updated after check-out.");
                        LoadReservations();
                        ResetReservationEditor(clearGridSelection: false);
                        return;
                    }
                }

                transaction.Commit();
                LoadReservations();
                ResetReservationEditor(clearGridSelection: false);
                MessageBox.Show("Guest checked out successfully.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not check out the guest: " + ex.Message);
            }
        }

        private void cmbRooms_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!_loadingReservation && !_editingReservationId.HasValue)
                textBox1.Clear();

            if (cmbRooms.SelectedItem is DataRowView room)
            {
                txtRoomType.Text = Convert.ToString(room["RoomType"]) ?? "";
                UpdateTotalAmount(room);
            }
            else
            {
                txtRoomType.Clear();
                txtTotalAmount.Clear();
            }
        }

        private void UpdateTotalAmount(DataRowView room)
        {
            int nights = (dtpTo.Value.Date - dtpFrom.Value.Date).Days;
            if (nights <= 0 || room["PricePerNight"] == DBNull.Value)
            {
                txtTotalAmount.Clear();
                return;
            }

            decimal pricePerNight = Convert.ToDecimal(room["PricePerNight"]);
            txtTotalAmount.Text = (pricePerNight * nights).ToString("N2");
        }


        private async void btnConfirmReg_Click(object? sender, EventArgs e)
        {
            if (cmbAdults.SelectedIndex < 0 || cmbRooms.SelectedIndex < 0)
            {
                MessageBox.Show("Please select a customer and an available room.");
                return;
            }

            DateTime checkIn = dtpFrom.Value.Date;
            DateTime checkOut = dtpTo.Value.Date;

            if (checkIn >= checkOut)
            {
                MessageBox.Show("Check-out date must be after check-in date.");
                return;
            }

            if (!int.TryParse(Convert.ToString(cmbAdults.SelectedValue), out int customerId) ||
                !int.TryParse(Convert.ToString(cmbRooms.SelectedValue), out int roomId))
            {
                MessageBox.Show("Please select a valid customer and room.");
                return;
            }

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();

                const string conflictSql = @"
            SELECT COUNT(1)
            FROM dbo.Reservations
            WHERE RoomId = @RoomId
              AND Status NOT IN (N'Cancelled', N'Checked Out')
              AND (@IgnoreReservationId IS NULL OR ReservationId <> @IgnoreReservationId)
              AND @CheckInDate < CheckOutDate
              AND @CheckOutDate > CheckInDate;";

                using (var checkCommand = new SqlCommand(
                    conflictSql, connection, transaction))
                {
                    checkCommand.Parameters.AddWithValue("@RoomId", roomId);
                    checkCommand.Parameters.AddWithValue("@CheckInDate", checkIn);
                    checkCommand.Parameters.AddWithValue("@CheckOutDate", checkOut);
                    checkCommand.Parameters.Add("@IgnoreReservationId", SqlDbType.Int).Value =
                        (object?)_editingReservationId ?? DBNull.Value;

                    if (Convert.ToInt32(checkCommand.ExecuteScalar()) > 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("This room already has a reservation for those dates.");
                        return;
                    }
                }

                const string priceSql = @"
            SELECT PricePerNight
            FROM dbo.Rooms
            WHERE RoomId = @RoomId
              AND Status IN (N'Available', N'Reserved', N'Occupied');";

                using var priceCommand =
                    new SqlCommand(priceSql, connection, transaction);
                priceCommand.Parameters.AddWithValue("@RoomId", roomId);

                object? priceValue = priceCommand.ExecuteScalar();

                if (priceValue == null || priceValue == DBNull.Value)
                {
                    transaction.Rollback();
                    MessageBox.Show("The selected room is no longer available.");
                    return;
                }

                decimal pricePerNight = Convert.ToDecimal(priceValue);
                int numberOfNights = (checkOut - checkIn).Days;
                decimal totalAmount = pricePerNight * numberOfNights;

                const string insertSql = @"
            INSERT INTO dbo.Reservations
                (CustomerId, RoomId, CheckInDate, CheckOutDate, Status, TotalAmount)
            OUTPUT INSERTED.ReservationId
            VALUES
                (@CustomerId, @RoomId, @CheckInDate, @CheckOutDate,
                 N'Confirmed', @TotalAmount);";

                int newReservationId;
                using (var insertCommand = new SqlCommand(
                    insertSql, connection, transaction))
                {
                    insertCommand.Parameters.AddWithValue("@CustomerId", customerId);
                    insertCommand.Parameters.AddWithValue("@RoomId", roomId);
                    insertCommand.Parameters.AddWithValue("@CheckInDate", checkIn);
                    insertCommand.Parameters.AddWithValue("@CheckOutDate", checkOut);
                    insertCommand.Parameters.AddWithValue("@TotalAmount", totalAmount);

                    newReservationId = Convert.ToInt32(insertCommand.ExecuteScalar());
                }

                const string reserveRoomSql = @"
                    UPDATE dbo.Rooms
                    SET Status = CASE WHEN Status = N'Available' THEN N'Reserved' ELSE Status END
                    WHERE RoomId = @RoomId
                      AND Status IN (N'Available', N'Reserved', N'Occupied');";

                using (var reserveRoomCommand = new SqlCommand(
                    reserveRoomSql, connection, transaction))
                {
                    reserveRoomCommand.Parameters.AddWithValue("@RoomId", roomId);

                    if (reserveRoomCommand.ExecuteNonQuery() == 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("The selected room is no longer available.");
                        return;
                    }
                }

                transaction.Commit();
                string reservationReference = ReservationCode.Format(newReservationId);
                string roomDescription = string.IsNullOrWhiteSpace(cmbRooms.Text)
                    ? $"room {roomId}"
                    : cmbRooms.Text;
                bool networkNoticeSent = await HotelNetworkClient.TrySendThroughAnyConnectedClientAsync(HotelNetworkMessage.Create(
                    "reservation_update",
                    $"Reservation {reservationReference} confirmed for {roomDescription}, {checkIn:yyyy-MM-dd} to {checkOut:yyyy-MM-dd}."));
                LoadReservations();
                ResetReservationEditor(clearGridSelection: false);
                string networkStatus = networkNoticeSent
                    ? "The Hotel Server was notified."
                    : "The reservation was saved, but this HotelSystem window is not connected to the Hotel Server. Open Hotel Network from this same window and connect before expecting client notifications.";
                MessageBox.Show($"Reservation saved successfully. Total: {totalAmount:0.00}{Environment.NewLine}{networkStatus}");
                textBox1.Text = reservationReference;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the reservation: " + ex.Message);
            }
        }

        private void btnUpdateReservation_Click(object? sender, EventArgs e)
        {
            if (!_editingReservationId.HasValue)
            {
                MessageBox.Show("Select a confirmed reservation from the list first.");
                return;
            }

            if (cmbAdults.SelectedIndex < 0 || cmbRooms.SelectedIndex < 0 ||
                !int.TryParse(Convert.ToString(cmbAdults.SelectedValue), out int customerId) ||
                !int.TryParse(Convert.ToString(cmbRooms.SelectedValue), out int roomId))
            {
                MessageBox.Show("Select a customer and an available room.");
                return;
            }

            DateTime checkIn = dtpFrom.Value.Date;
            DateTime checkOut = dtpTo.Value.Date;
            if (checkIn >= checkOut)
            {
                MessageBox.Show("Check-out date must be after check-in date.");
                return;
            }

            int reservationId = _editingReservationId.Value;

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();

                const string oldRoomSql = @"
                    SELECT RoomId
                    FROM dbo.Reservations WITH (UPDLOCK, HOLDLOCK)
                    WHERE ReservationId = @ReservationId
                      AND Status = N'Confirmed';";

                int oldRoomId;
                using (var command = new SqlCommand(oldRoomSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@ReservationId", reservationId);
                    object? result = command.ExecuteScalar();
                    if (result == null || result == DBNull.Value)
                    {
                        transaction.Rollback();
                        MessageBox.Show("Only a confirmed reservation can be updated.");
                        LoadReservations();
                        ResetReservationEditor(clearGridSelection: false);
                        return;
                    }
                    oldRoomId = Convert.ToInt32(result);
                }

                const string conflictSql = @"
                    SELECT COUNT(1)
                    FROM dbo.Reservations
                    WHERE RoomId = @RoomId
                      AND ReservationId <> @ReservationId
                      AND Status NOT IN (N'Cancelled', N'Checked Out')
                      AND @CheckInDate < CheckOutDate
                      AND @CheckOutDate > CheckInDate;";

                using (var command = new SqlCommand(conflictSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@RoomId", roomId);
                    command.Parameters.AddWithValue("@ReservationId", reservationId);
                    command.Parameters.AddWithValue("@CheckInDate", checkIn);
                    command.Parameters.AddWithValue("@CheckOutDate", checkOut);
                    if (Convert.ToInt32(command.ExecuteScalar()) > 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("That room already has a reservation for the selected dates.");
                        return;
                    }
                }

                const string priceSql = @"
                    SELECT PricePerNight
                    FROM dbo.Rooms
                    WHERE RoomId = @RoomId
                      AND Status IN (N'Available', N'Reserved', N'Occupied');";

                decimal pricePerNight;
                using (var command = new SqlCommand(priceSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@RoomId", roomId);
                    object? result = command.ExecuteScalar();
                    if (result == null || result == DBNull.Value)
                    {
                        transaction.Rollback();
                        MessageBox.Show("The selected room is no longer available.");
                        return;
                    }
                    pricePerNight = Convert.ToDecimal(result);
                }

                int numberOfNights = (checkOut - checkIn).Days;
                decimal totalAmount = pricePerNight * numberOfNights;

                const string paidAmountSql = @"
                    SELECT COALESCE(SUM(Amount), 0)
                    FROM dbo.Payments
                    WHERE ReservationId = @ReservationId
                      AND Status = N'Paid';";

                using (var command = new SqlCommand(paidAmountSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@ReservationId", reservationId);
                    decimal amountAlreadyPaid = Convert.ToDecimal(command.ExecuteScalar());
                    if (amountAlreadyPaid > totalAmount)
                    {
                        transaction.Rollback();
                        MessageBox.Show(
                            $"The new total ({totalAmount:0.00}) cannot be less than the amount already paid ({amountAlreadyPaid:0.00}).");
                        return;
                    }
                }

                const string updateSql = @"
                    UPDATE dbo.Reservations
                    SET CustomerId = @CustomerId,
                        RoomId = @RoomId,
                        CheckInDate = @CheckInDate,
                        CheckOutDate = @CheckOutDate,
                        TotalAmount = @TotalAmount
                    WHERE ReservationId = @ReservationId
                      AND Status = N'Confirmed';";

                using (var command = new SqlCommand(updateSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@CustomerId", customerId);
                    command.Parameters.AddWithValue("@RoomId", roomId);
                    command.Parameters.AddWithValue("@CheckInDate", checkIn);
                    command.Parameters.AddWithValue("@CheckOutDate", checkOut);
                    command.Parameters.AddWithValue("@TotalAmount", totalAmount);
                    command.Parameters.AddWithValue("@ReservationId", reservationId);
                    if (command.ExecuteNonQuery() == 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("The reservation could not be updated.");
                        return;
                    }
                }

                const string reserveRoomSql = @"
                    UPDATE dbo.Rooms
                    SET Status = CASE WHEN Status = N'Available' THEN N'Reserved' ELSE Status END
                    WHERE RoomId = @RoomId
                      AND Status IN (N'Available', N'Reserved', N'Occupied');";

                using (var command = new SqlCommand(reserveRoomSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@RoomId", roomId);
                    if (command.ExecuteNonQuery() == 0)
                    {
                        transaction.Rollback();
                        MessageBox.Show("The selected room is no longer available.");
                        return;
                    }
                }

                const string releaseOldRoomSql = @"
                    UPDATE room
                    SET Status = N'Available'
                    FROM dbo.Rooms AS room
                    WHERE room.RoomId = @OldRoomId
                      AND room.RoomId <> @NewRoomId
                      AND room.Status = N'Reserved'
                      AND NOT EXISTS
                      (
                          SELECT 1
                          FROM dbo.Reservations AS r
                          WHERE r.RoomId = room.RoomId
                            AND r.Status IN (N'Confirmed', N'Checked In')
                            AND r.CheckOutDate > CAST(SYSDATETIME() AS date)
                      );";

                using (var command = new SqlCommand(releaseOldRoomSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@OldRoomId", oldRoomId);
                    command.Parameters.AddWithValue("@NewRoomId", roomId);
                    command.ExecuteNonQuery();
                }

                transaction.Commit();
                LoadReservations();
                ResetReservationEditor(clearGridSelection: false);
                MessageBox.Show($"Reservation updated successfully. New total: {totalAmount:0.00}");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the reservation: " + ex.Message);
            }
        }





        private void btnCancel_Click(object? sender, EventArgs e)
        {
            ResetReservationEditor(clearGridSelection: true);
        }
        private void FrmReservationManagement_Load(object sender, EventArgs e)
        {
        }

        private void lblGrandHotel_Click(object sender, EventArgs e)
        {
        }

        private void btnPayments_Click(object sender, EventArgs e)
        {
        }

        private void btnRoom_Click(object sender, EventArgs e)
        {
        }

        private void lblBooking_Click(object sender, EventArgs e)
        {

        }

        private void picboxReservInfo_Click(object sender, EventArgs e)
        {
        }

        private void pnlSidebar_Paint(object sender, PaintEventArgs e)
        {

        }

        // =====================================
        // SIDEBAR HOVER & ACTIVE PAGE
        // =====================================

        private readonly Color normalColor = Color.FromArgb(6, 40, 62);
        private readonly Color hoverColor = Color.FromArgb(20, 65, 90);
        private readonly Color activeColor = Color.FromArgb(30, 83, 115);
        private readonly Color pressedColor = Color.FromArgb(3, 28, 45);
        private SqlConnection connection;
        private SqlTransaction transaction;
        private object roomId;
        private object checkIn;
        private object checkOut;
        private object customerId;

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
            return AppPage.Reservations;
        }

        private void ApplyResponsiveLayout()
        {
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MinimumSize = new Size(1100, 750);
            this.StartPosition = FormStartPosition.CenterScreen;

            // Fixed sidebar
            pnlSidebar.Dock = DockStyle.Left;
            pnlSidebar.Width = 400;

            // Resize layout whenever the form changes size
            this.Resize += (s, e) => ArrangeReservationControls();

            ArrangeReservationControls();
        }

        private void ArrangeReservationControls()
        {
            if (this.WindowState == FormWindowState.Minimized)
                return;

            int sidebarWidth = pnlSidebar.Width;
            int formWidth = this.ClientSize.Width;
            int formHeight = this.ClientSize.Height;

            int leftMargin = sidebarWidth + 20;
            int rightMargin = 25;
            int availableWidth = formWidth - leftMargin - rightMargin;

            panel1.Location = new Point(sidebarWidth, 0);
            panel1.Size = new Size(formWidth - sidebarWidth, 140);

            int panelY = 155;
            int panelHeight = 350;
            pnlNewReservation.Location = new Point(leftMargin, panelY);
            pnlNewReservation.Size = new Size(availableWidth, panelHeight);

            // Arrange the four first-row fields in separate columns.
            int innerMargin = 22;
            int columnGap = 18;
            int columnWidth = Math.Max(
                120,
                (availableWidth - (innerMargin * 2) - (columnGap * 3)) / 4);

            int col1 = innerMargin;
            int col2 = col1 + columnWidth + columnGap;
            int col3 = col2 + columnWidth + columnGap;
            int col4 = col3 + columnWidth + columnGap;

            lblAdults.Location = new Point(col1, 70);
            cmbAdults.Location = new Point(col1, 102);
            cmbAdults.Width = columnWidth;

            lblRoom.Location = new Point(col2, 70);
            cmbRooms.Location = new Point(col2, 102);
            cmbRooms.Width = columnWidth;

            lblChildren.Location = new Point(col3, 70);
            txtRoomType.Location = new Point(col3, 102);
            txtRoomType.Width = columnWidth;

            lbltotalamount.Location = new Point(col4, 70);
            txtTotalAmount.Location = new Point(col4, 102);
            txtTotalAmount.Width = columnWidth;

            lblFrom.Location = new Point(col1, 180);
            dtpFrom.Location = new Point(col1, 209);
            dtpFrom.Width = columnWidth;

            lblTo.Location = new Point(col2, 180);
            dtpTo.Location = new Point(col2, 209);
            dtpTo.Width = columnWidth;

            lblReservationID.Location = new Point(col3, 180);
            textBox1.Location = new Point(col3, 209);
            textBox1.Width = columnWidth;

            btnConfirmReg.Location = new Point(col1, 275);
            btnConfirmReg.Size = new Size(columnWidth, 55);

            btnUpdateReservation.Location = new Point(col3, 275);
            btnUpdateReservation.Size = new Size(columnWidth, 55);

            btnCancel.Location = new Point(col4, 275);
            btnCancel.Size = new Size(columnWidth, 55);

            int searchY = panelY + panelHeight + 15;
            txtSearch.Location = new Point(leftMargin, searchY);
            const int toolbarGap = 8;
            const int checkButtonWidth = 112;
            const int cancelButtonWidth = 145;
            int toolbarWidth = checkButtonWidth * 2 + cancelButtonWidth + toolbarGap * 3;
            txtSearch.Width = Math.Min(350, Math.Max(140, availableWidth - toolbarWidth - toolbarGap));

            int toolbarX = leftMargin + txtSearch.Width + toolbarGap;
            btnCheckIn.Location = new Point(toolbarX, searchY - 3);
            btnCheckIn.Size = new Size(checkButtonWidth, 34);

            toolbarX += checkButtonWidth + toolbarGap;
            btnCheckOut.Location = new Point(toolbarX, searchY - 3);
            btnCheckOut.Size = new Size(checkButtonWidth, 34);

            toolbarX += checkButtonWidth + toolbarGap;
            btnCancelReservation.Location = new Point(toolbarX, searchY - 3);
            btnCancelReservation.Size = new Size(cancelButtonWidth, 34);

            int gridY = searchY + 50;
            int gridHeight = Math.Max(150, formHeight - gridY - 25);
            dgvReservations.Location = new Point(leftMargin, gridY);
            dgvReservations.Size = new Size(availableWidth, gridHeight);
            dgvReservations.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Bottom |
                AnchorStyles.Left |
                AnchorStyles.Right;
            dgvReservations.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            colResID.FillWeight = 140;
            colCustomer.FillWeight = 140;
            colRoom.FillWeight = 70;
            colCheckIn.FillWeight = 110;
            colCheckOut.FillWeight = 110;
            colStatus.FillWeight = 100;
        }
        private void lbltotalamount_Click(object sender, EventArgs e)
        {

        }

        private void cmbRooms_SelectedIndexChanged_1(object sender, EventArgs e)
        {

        }
    }
}
