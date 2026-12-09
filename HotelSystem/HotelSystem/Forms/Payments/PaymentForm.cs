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
    public partial class PaymentForm : Form
    {
        private decimal selectedBalanceDue;

        public PaymentForm()
        {
            InitializeComponent();

            btnClear.Click += btnClear_Click;

            Nav.Wire(this);

            ApplyResponsiveLayout();
            SetupSidebarHover();

            // Keep the Reports link readable on the dark sidebar with Windows themes.
            btnReports.ForeColor = Color.White;
            btnReports.BackColor = normalColor;
            btnReports.UseVisualStyleBackColor = false;
            btnReports.FlatStyle = FlatStyle.Flat;
        }
        private void lblSubtitle_Click(object sender, EventArgs e)
        {

        }

        private void PaymentForm_Click(object sender, EventArgs e)
        {

        }

        private void lblTotalTitle_Click(object sender, EventArgs e)
        {

        }

        private void lblPaidTitle_Click(object sender, EventArgs e)
        {

        }

        private void notifyIcon1_MouseDoubleClick(object sender, MouseEventArgs e)
        {

        }

        private void label2_Click(object sender, EventArgs e)
        {

        }

        private void BK003_SelectedIndexChanged(object sender, EventArgs e)
        {
            txtPaymentAmount.Clear();

            if (cbReservationId.SelectedItem is not DataRowView reservation)
            {
                txtGuestName.Clear();
                txtTotalAmount.Clear();
                selectedBalanceDue = 0;
                return;
            }

            txtGuestName.Text = Convert.ToString(reservation["FullName"]) ?? "";
            selectedBalanceDue = Convert.ToDecimal(reservation["BalanceDue"]);
            txtTotalAmount.Text = selectedBalanceDue.ToString("0.00");
        }
        private void iconPictureBox3_Click(object sender, EventArgs e)
        {

        }

        private void RbBankTransfer_CheckedChanged(object sender, EventArgs e)
        {

        }

        private void RbCash_CheckedChanged(object sender, EventArgs e)
        {

        }

        private void rbCreditCard_CheckedChanged(object sender, EventArgs e)
        {
       
            if (rbCreditCard.Checked)
            {
                rbBankTransfer.Checked = false;
                rbCash.Checked = false;
            }
        }

        private void rbBankTransfer_CheckedChanged(object sender, EventArgs e)
        {
            if (rbBankTransfer.Checked)
            {
                rbCreditCard.Checked = false;
                rbCash.Checked = false;
            }
        }

        private void rbCash_CheckedChanged(object sender, EventArgs e)
        {
            if (rbCash.Checked)
            {
                rbCreditCard.Checked = false;
                rbBankTransfer.Checked = false;
            }
        }
        

        private void faCreditCard_Click(object sender, EventArgs e)
        {

        }

        private void btnConfirmPayment_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(Convert.ToString(cbReservationId.SelectedValue), out int reservationId))
            {
                MessageBox.Show("Please select a reservation.", "Payment",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cbReservationId.Focus();
                return;
            }

            if (!decimal.TryParse(txtPaymentAmount.Text, out decimal paymentAmount) ||
                paymentAmount <= 0 || paymentAmount > selectedBalanceDue)
            {
                MessageBox.Show(
                    $"Enter an amount greater than zero and no more than the remaining balance ({selectedBalanceDue:0.00}).",
                    "Payment", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPaymentAmount.Focus();
                return;
            }

            string paymentMethod = rbCreditCard.Checked ? "Credit Card" :
                rbBankTransfer.Checked ? "Bank Transfer" :
                rbCash.Checked ? "Cash" : string.Empty;

            if (string.IsNullOrWhiteSpace(paymentMethod))
            {
                MessageBox.Show("Please select a payment method.", "Payment",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string paymentStatus = cmbPaymentStatus.SelectedItem?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(paymentStatus))
            {
                MessageBox.Show("Please select a payment status.", "Payment",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbPaymentStatus.Focus();
                return;
            }

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);

                const string balanceSql = @"
                    SELECT r.TotalAmount - COALESCE
                    (
                        (
                            SELECT SUM(p.Amount)
                            FROM dbo.Payments AS p WITH (UPDLOCK, HOLDLOCK)
                            WHERE p.ReservationId = r.ReservationId
                              AND p.Status = N'Paid'
                        ), 0
                    )
                    FROM dbo.Reservations AS r WITH (UPDLOCK, HOLDLOCK)
                    WHERE r.ReservationId = @ReservationId
                      AND r.Status IN (N'Confirmed', N'Checked In', N'Checked Out');";

                decimal currentBalance;
                using (var balanceCommand = new SqlCommand(balanceSql, connection, transaction))
                {
                    balanceCommand.Parameters.AddWithValue("@ReservationId", reservationId);
                    object? balanceValue = balanceCommand.ExecuteScalar();
                    if (balanceValue == null || balanceValue == DBNull.Value)
                    {
                        transaction.Rollback();
                        MessageBox.Show("This reservation cannot receive a payment.", "Payment",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        LoadReservationOptions();
                        ClearPaymentFields();
                        return;
                    }

                    currentBalance = Convert.ToDecimal(balanceValue);
                }

                if (paymentAmount > currentBalance)
                {
                    transaction.Rollback();
                    MessageBox.Show(
                        $"The remaining balance changed. The current balance is {currentBalance:0.00}. Select the reservation again.",
                        "Payment", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    LoadReservationOptions();
                    ClearPaymentFields();
                    return;
                }

                const string insertSql = @"
                    INSERT INTO dbo.Payments (ReservationId, Amount, PaymentMethod, Status)
                    VALUES (@ReservationId, @Amount, @Method, @Status);";

                using (var command = new SqlCommand(insertSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@ReservationId", reservationId);
                    command.Parameters.AddWithValue("@Amount", paymentAmount);
                    command.Parameters.AddWithValue("@Method", paymentMethod);
                    command.Parameters.AddWithValue("@Status", paymentStatus);
                    command.ExecuteNonQuery();
                }

                transaction.Commit();

                LoadPayments();
                LoadReservationOptions();
                ClearPaymentFields();

                MessageBox.Show("Payment recorded successfully.", "Payment",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the payment: " + ex.Message,
                    "Payment", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private void picclear_Click(object sender, EventArgs e)
        {
            ClearPaymentFields();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearPaymentFields();
        }

        private void ClearPaymentFields()
        {
            cbReservationId.SelectedIndex = -1;
            txtGuestName.Clear();
            txtTotalAmount.Clear();
            txtPaymentAmount.Clear();
            selectedBalanceDue = 0;
            cmbPaymentStatus.SelectedItem = "Paid";
            UpdatePaymentSummary();
            rbCreditCard.Checked = true;
        }
        private void Picture_Click(object sender, EventArgs e)
        {

        }

        private void txtPaymentAmount_TextChanged(object sender, EventArgs e)
        {

        }

        private void txtTotalAmount_TextChanged(object sender, EventArgs e)
        {

        }

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        private void Panelpayment_Paint(object sender, PaintEventArgs e)
        {

        }

        private void pichome_Click(object sender, EventArgs e)
        {

        }
        private void LoadReservationOptions()
        {
            try
            {
                const string sql = @"
                    SELECT r.ReservationId,
                           c.FullName,
                           r.TotalAmount,
                           r.TotalAmount - COALESCE(
                               SUM(CASE WHEN p.Status = N'Paid'
                                        THEN p.Amount ELSE 0 END), 0) AS BalanceDue
                    FROM dbo.Reservations AS r
                    INNER JOIN dbo.Customers AS c
                        ON c.CustomerId = r.CustomerId
                    LEFT JOIN dbo.Payments AS p
                        ON p.ReservationId = r.ReservationId
                    WHERE r.Status IN (N'Confirmed', N'Checked In', N'Checked Out')
                    GROUP BY r.ReservationId, c.FullName, r.TotalAmount
                    HAVING r.TotalAmount - COALESCE(
                               SUM(CASE WHEN p.Status = N'Paid'
                                        THEN p.Amount ELSE 0 END), 0) > 0
                    ORDER BY r.ReservationId;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var adapter = new SqlDataAdapter(sql, connection);
                var reservations = new DataTable();
                adapter.Fill(reservations);

                reservations.Columns.Add("ReservationCode", typeof(string));
                foreach (DataRow reservation in reservations.Rows)
                {
                    reservation["ReservationCode"] =
                        ReservationCode.Format(reservation["ReservationId"]);
                }

                cbReservationId.DataSource = null;
                cbReservationId.DisplayMember = "ReservationCode";
                cbReservationId.ValueMember = "ReservationId";
                cbReservationId.DataSource = reservations;
                cbReservationId.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load reservations for payment: " + ex.Message);
            }
        }

        private void LoadPayments()
        {
            try
            {
                dgvPayments.Rows.Clear();

                const string sql = @"
                    SELECT p.PaymentId,
                           c.FullName,
                           p.ReservationId,
                           p.Amount,
                           p.PaymentMethod,
                           p.Status
                    FROM dbo.Payments AS p
                    INNER JOIN dbo.Reservations AS r
                        ON r.ReservationId = p.ReservationId
                    INNER JOIN dbo.Customers AS c
                        ON c.CustomerId = r.CustomerId
                    ORDER BY p.PaymentId DESC;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);
                connection.Open();

                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    dgvPayments.Rows.Add(
                        Convert.ToString(reader["PaymentId"]) ?? "",
                        Convert.ToString(reader["FullName"]) ?? "",
                        ReservationCode.Format(reader["ReservationId"]),
                        Convert.ToDecimal(reader["Amount"]).ToString("N2"),
                        Convert.ToString(reader["PaymentMethod"]) ?? "",
                        Convert.ToString(reader["Status"]) ?? "");
                }

                UpdatePaymentSummary();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load payments: " + ex.Message);
            }
        }

        private void PaymentForm_Load(object sender, EventArgs e)
        {
            cbReservationId.DropDownStyle = ComboBoxStyle.DropDownList;
            txtGuestName.ReadOnly = true;
            txtTotalAmount.ReadOnly = true;
            lblTotalAmount.Text = "Balance Due";

            cmbPaymentStatus.Items.Clear();
            cmbPaymentStatus.Items.AddRange(
                new object[] { "Paid", "Pending", "Cancelled", "Refunded" });
            cmbPaymentStatus.SelectedItem = "Paid";

            LoadReservationOptions();
            LoadPayments();
        }
        private void UpdatePaymentSummary()
        {
            decimal total = 0;
            int paid = 0, pending = 0, cancelled = 0;

            foreach (DataGridViewRow row in dgvPayments.Rows)
            {
                if (row.IsNewRow)
                    continue;

                decimal.TryParse(
                    Convert.ToString(row.Cells["txtAmount"].Value),
                    out decimal amount);
                total += amount;

                string status = Convert.ToString(row.Cells["txtStatus"].Value) ?? "";

                if (status.Equals("Paid", StringComparison.OrdinalIgnoreCase))
                    paid++;
                else if (status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
                    pending++;
                else if (status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                    cancelled++;
            }

            lblTotalNumber.Text = $"EGP {total:N0}";
            lblPaidNumber.Text = paid.ToString();
            lblPendingNumber.Text = pending.ToString();
            lblCancelledNumber.Text = cancelled.ToString();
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
            return AppPage.Payments;
        }


        private void ApplyResponsiveLayout()
        {
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MinimumSize = new Size(1200, 800);
            this.StartPosition = FormStartPosition.CenterScreen;

            // Sidebar
            panlsidebar.Dock = DockStyle.Left;
            panlsidebar.Width = 400;

            // Re-arrange everything when the window is resized
            this.Resize += (sender, e) => ArrangePaymentControls();

            ArrangePaymentControls();
        }

        private void ArrangePaymentControls()
        {
            if (this.WindowState == FormWindowState.Minimized)
                return;

            int sidebarWidth = panlsidebar.Width;
            int formWidth = this.ClientSize.Width;
            int formHeight = this.ClientSize.Height;

            int margin = 20;
            int gap = 10;

            int contentWidth = formWidth - sidebarWidth;

            // Header
            pnlHeader.Location = new Point(sidebarWidth, 0);
            pnlHeader.Size = new Size(contentWidth, 140);

            // Four statistic cards - equal widths
            int cardsWidth = contentWidth - (margin * 2);
            int cardWidth = (cardsWidth - (gap * 3)) / 4;
            int cardsTop = 160;
            int cardHeight = 85;

            RoundedPanel[] cards =
            {
        panelTotal,
        panelpaid,
        panelPending,
        panelCancelled
    };

            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].Location = new Point(
                    sidebarWidth + margin + i * (cardWidth + gap),
                    cardsTop
                );

                cards[i].Size = new Size(cardWidth, cardHeight);
            }

            // Main content area
            int contentTop = cardsTop + cardHeight + 15;
            int contentHeight = Math.Max(200, formHeight - contentTop - 15);

            // Payment form on the left
            int recordWidth = 420;

            panelRecord.Location = new Point(
                sidebarWidth + margin,
                contentTop
            );

            panelRecord.Size = new Size(
                recordWidth,
                contentHeight
            );

            // Allow scrolling inside the payment form if needed
            panelRecord.AutoScroll = true;

            // Keep the payment form header across the panel
            panelRecordHeader.Dock = DockStyle.Top;
            panelRecordHeader.BringToFront();

            // Payments table on the right
            int tableX = sidebarWidth + margin + recordWidth + gap;
            int tableWidth = formWidth - tableX - margin;

            dgvPayments.Location = new Point(tableX, contentTop);
            dgvPayments.Size = new Size(
                Math.Max(250, tableWidth),
                contentHeight
            );

            dgvPayments.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Bottom |
                AnchorStyles.Left |
                AnchorStyles.Right;

            dgvPayments.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;
        }


    }
}
