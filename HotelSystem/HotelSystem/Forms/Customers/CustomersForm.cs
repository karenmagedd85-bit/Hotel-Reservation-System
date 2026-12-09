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
    public partial class CustomersForm : Form
    {
        private readonly Label _customerSearchLabel = new();
        private readonly TextBox _customerSearchBox = new();
        private readonly Label _customerCountLabel = new();

        public CustomersForm()
        {
            InitializeComponent();
            InitializeCustomerPage();
            btnUpdate.Click += btnUpdate_Click;
            dgvCustomers.SelectionChanged += dgvCustomers_SelectionChanged;
            _customerSearchBox.TextChanged += (_, _) => ApplyCustomerSearch();

            Nav.Wire(this);

            SetupSidebarHover();
            ApplyResponsiveLayout();
            Resize += (_, _) => ApplyResponsiveLayout();
            UpdateCustomerActionButtons();

        }

        private void InitializeCustomerPage()
        {
            BackColor = Color.FromArgb(244, 246, 250);
            pnlCustomerInfo.BackColor = Color.White;
            pnlCustomersList.BackColor = Color.White;
            pnlCustomersList.ForeColor = Color.FromArgb(35, 43, 55);

            _customerSearchLabel.Text = "Search";
            _customerSearchLabel.AutoSize = true;
            _customerSearchLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _customerSearchLabel.ForeColor = Color.FromArgb(64, 64, 64);
            _customerSearchLabel.BackColor = Color.White;

            _customerSearchBox.Font = new Font("Segoe UI", 9.5F);
            _customerSearchBox.BorderStyle = BorderStyle.FixedSingle;
            _customerSearchBox.AccessibleName = "Search customers";

            _customerCountLabel.Font = new Font("Segoe UI", 9F);
            _customerCountLabel.ForeColor = Color.DimGray;
            _customerCountLabel.BackColor = Color.White;
            _customerCountLabel.TextAlign = ContentAlignment.MiddleRight;

            pnlCustomersList.Controls.Add(_customerSearchLabel);
            pnlCustomersList.Controls.Add(_customerSearchBox);
            pnlCustomersList.Controls.Add(_customerCountLabel);

            lblCustomersList.AutoSize = false;
            lblCustomersList.BackColor = Color.White;
            lblCustomersList.ForeColor = Color.FromArgb(23, 43, 77);
            lblCustomersList.Text = "Customers List";

            dgvCustomers.Dock = DockStyle.None;
            dgvCustomers.EnableHeadersVisualStyles = false;
            dgvCustomers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(6, 40, 62);
            dgvCustomers.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvCustomers.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(6, 40, 62);
            dgvCustomers.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            dgvCustomers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            dgvCustomers.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvCustomers.ColumnHeadersHeight = 42;

            dgvCustomers.DefaultCellStyle.BackColor = Color.White;
            dgvCustomers.DefaultCellStyle.ForeColor = Color.FromArgb(31, 41, 55);
            dgvCustomers.DefaultCellStyle.SelectionBackColor = Color.FromArgb(35, 138, 145);
            dgvCustomers.DefaultCellStyle.SelectionForeColor = Color.White;
            dgvCustomers.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F);
            dgvCustomers.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvCustomers.DefaultCellStyle.Padding = new Padding(8, 0, 6, 0);
            dgvCustomers.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(245, 248, 251);
            dgvCustomers.AlternatingRowsDefaultCellStyle.ForeColor = Color.FromArgb(31, 41, 55);
            dgvCustomers.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(35, 138, 145);
            dgvCustomers.AlternatingRowsDefaultCellStyle.SelectionForeColor = Color.White;
            dgvCustomers.RowTemplate.Height = 40;
            dgvCustomers.GridColor = Color.FromArgb(226, 232, 240);
            dgvCustomers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            Column1.HeaderText = "Customer ID";
            Column1.FillWeight = 85;
            colFullName.FillWeight = 125;
            colPhone.FillWeight = 115;
            colEmail.FillWeight = 145;
            colNationalID.FillWeight = 125;

            btnUpdate.Enabled = false;
            btnDelete.Enabled = false;
        }

        private void btnUpdate_Click(object? sender, EventArgs e)
        {
            if (dgvCustomers.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a customer first.");
                return;
            }

            DataGridViewRow selectedRow = dgvCustomers.SelectedRows[0];
            int customerId = Convert.ToInt32(selectedRow.Cells[0].Value);

            try
            {
                const string sql = @"
            UPDATE dbo.Customers
            SET FullName = @FullName,
                Phone = @Phone,
                Email = @Email,
                NationalId = @NationalId
            WHERE CustomerId = @CustomerId;";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);

                command.Parameters.AddWithValue("@FullName", txtFullName.Text.Trim());
                command.Parameters.AddWithValue("@Phone", txtPhone.Text.Trim());
                command.Parameters.AddWithValue("@Email", txtEmail.Text.Trim());
                command.Parameters.AddWithValue("@NationalId", txtNationalID.Text.Trim());
                command.Parameters.AddWithValue("@CustomerId", customerId);

                connection.Open();
                int updatedRows = command.ExecuteNonQuery();

                if (updatedRows > 0)
                {
                    selectedRow.Cells[1].Value = txtFullName.Text.Trim();
                    selectedRow.Cells[2].Value = txtPhone.Text.Trim();
                    selectedRow.Cells[3].Value = txtEmail.Text.Trim();
                    selectedRow.Cells[4].Value = txtNationalID.Text.Trim();

                    ClearCustomerFields();
                    ApplyCustomerSearch();
                    MessageBox.Show("Customer updated.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the customer: " + ex.Message);
            }
        }
        private void lblTitle_Click(object sender, EventArgs e)
        {

        }

        private void panel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (dgvCustomers.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a customer first.");
                return;
            }

            DataGridViewRow selectedRow = dgvCustomers.SelectedRows[0];
            int customerId = Convert.ToInt32(selectedRow.Cells[0].Value);

            DialogResult answer = MessageBox.Show(
                "Delete this customer and all associated reservations and payments?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (answer != DialogResult.Yes)
                return;

            try
            {
                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();

                using var transaction = connection.BeginTransaction();

                try
                {
                    const string deletePaymentsSql = @"
                DELETE p
                FROM dbo.Payments AS p
                INNER JOIN dbo.Reservations AS r
                    ON r.ReservationId = p.ReservationId
                WHERE r.CustomerId = @CustomerId;";

                    using (var command = new SqlCommand(
                        deletePaymentsSql, connection, transaction))
                    {
                        command.Parameters.AddWithValue("@CustomerId", customerId);
                        command.ExecuteNonQuery();
                    }

                    const string deleteReservationsSql =
                        "DELETE FROM dbo.Reservations WHERE CustomerId = @CustomerId;";

                    using (var command = new SqlCommand(
                        deleteReservationsSql, connection, transaction))
                    {
                        command.Parameters.AddWithValue("@CustomerId", customerId);
                        command.ExecuteNonQuery();
                    }

                    const string deleteCustomerSql =
                        "DELETE FROM dbo.Customers WHERE CustomerId = @CustomerId;";

                    using (var command = new SqlCommand(
                        deleteCustomerSql, connection, transaction))
                    {
                        command.Parameters.AddWithValue("@CustomerId", customerId);
                        command.ExecuteNonQuery();
                    }

                    transaction.Commit();

                    dgvCustomers.Rows.Remove(selectedRow);
                    ClearCustomerFields();
                    ApplyCustomerSearch();
                    MessageBox.Show("Customer and related records deleted.");
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete the customer: " + ex.Message);
            }
        }

        private void dgvCustomers_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            LoadCustomerFields(dgvCustomers.Rows[e.RowIndex]);
        }

        private void dgvCustomers_SelectionChanged(object? sender, EventArgs e)
        {
            UpdateCustomerActionButtons();

            if (dgvCustomers.SelectedRows.Count > 0)
                LoadCustomerFields(dgvCustomers.SelectedRows[0]);
        }

        private void LoadCustomerFields(DataGridViewRow row)
        {
            if (row.IsNewRow)
                return;

            txtFullName.Text = Convert.ToString(row.Cells[1].Value) ?? string.Empty;
            txtPhone.Text = Convert.ToString(row.Cells[2].Value) ?? string.Empty;
            txtEmail.Text = Convert.ToString(row.Cells[3].Value) ?? string.Empty;
            txtNationalID.Text = Convert.ToString(row.Cells[4].Value) ?? string.Empty;
        }

        private void UpdateCustomerActionButtons()
        {
            bool hasSelection = dgvCustomers.SelectedRows.Count > 0 &&
                !dgvCustomers.SelectedRows[0].IsNewRow;

            btnUpdate.Enabled = hasSelection;
            btnDelete.Enabled = hasSelection;
            btnUpdate.BackColor = hasSelection
                ? Color.FromArgb(23, 43, 77)
                : Color.FromArgb(174, 184, 197);
            btnDelete.BackColor = hasSelection
                ? Color.FromArgb(220, 83, 83)
                : Color.FromArgb(174, 184, 197);
        }

        private void ApplyCustomerSearch()
        {
            string search = _customerSearchBox.Text.Trim();
            DataGridViewRow? selectedRow = dgvCustomers.SelectedRows
                .Cast<DataGridViewRow>()
                .FirstOrDefault(row => !row.IsNewRow);
            int visibleCount = 0;

            dgvCustomers.ClearSelection();
            dgvCustomers.CurrentCell = null;

            foreach (DataGridViewRow row in dgvCustomers.Rows)
            {
                if (row.IsNewRow)
                    continue;

                bool matches = string.IsNullOrWhiteSpace(search);
                if (!matches)
                {
                    foreach (DataGridViewCell cell in row.Cells)
                    {
                        string value = cell.Value?.ToString() ?? string.Empty;
                        if (value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matches = true;
                            break;
                        }
                    }
                }

                row.Visible = matches;
                if (matches)
                    visibleCount++;
            }

            if (selectedRow is not null)
            {
                if (selectedRow.Visible)
                {
                    selectedRow.Selected = true;
                    dgvCustomers.CurrentCell = selectedRow.Cells[0];
                }
                else
                {
                    ClearCustomerFields();
                }
            }

            _customerCountLabel.Text = $"Showing {visibleCount} of {dgvCustomers.Rows.Count} customers";
            UpdateCustomerActionButtons();
        }

        private void lblCustomersList_Click(object sender, EventArgs e)
        {

        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearCustomerFields();
        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        private void picPayment_Click(object sender, EventArgs e)
        {

        }




        private int nextCustomerID = 1;
        private object dvgCustomers;

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtFullName.Text))
            {
                MessageBox.Show("Please enter customer name.");
                txtFullName.Focus();
                return;
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(
                txtPhone.Text, @"^01[0125][0-9]{8}$"))
            {
                MessageBox.Show("Enter a valid Egyptian phone number.");
                txtPhone.Focus();
                return;
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(
                txtNationalID.Text, @"^[0-9]{14}$"))
            {
                MessageBox.Show("National ID must be 14 digits.");
                txtNationalID.Focus();
                return;
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(
                txtEmail.Text, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                MessageBox.Show("Enter a valid email.");
                txtEmail.Focus();
                return;
            }

            try
            {
                const string sql = @"
            INSERT INTO dbo.Customers (FullName, Phone, Email, NationalId)
            OUTPUT INSERTED.CustomerId
            VALUES (@FullName, @Phone, @Email, @NationalId);";

                using var connection = new SqlConnection(Db.ConnectionString);
                using var command = new SqlCommand(sql, connection);

                command.Parameters.AddWithValue("@FullName", txtFullName.Text.Trim());
                command.Parameters.AddWithValue("@Phone", txtPhone.Text.Trim());
                command.Parameters.AddWithValue("@Email", txtEmail.Text.Trim());
                command.Parameters.AddWithValue("@NationalId", txtNationalID.Text.Trim());

                connection.Open();

                int newId = Convert.ToInt32(command.ExecuteScalar());

                dgvCustomers.Rows.Add(
                    newId,
                    txtFullName.Text.Trim(),
                    txtPhone.Text.Trim(),
                    txtEmail.Text.Trim(),
                    txtNationalID.Text.Trim());

                txtFullName.Clear();
                txtPhone.Clear();
                txtEmail.Clear();
                txtNationalID.Clear();

                ApplyCustomerSearch();
                MessageBox.Show("Customer saved to the database.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the customer: " + ex.Message);
            }
        }
        private void CustomersForm_Load(object sender, EventArgs e)
        {
            try
            {
                dgvCustomers.Rows.Clear();

                using var connection = new SqlConnection(Db.ConnectionString);
                connection.Open();

                const string sql = @"
            SELECT CustomerId, FullName, Phone, Email, NationalId
            FROM dbo.Customers
            ORDER BY CustomerId";

                using var command = new SqlCommand(sql, connection);
                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    dgvCustomers.Rows.Add(
                        reader["CustomerId"],
                        reader["FullName"],
                        reader["Phone"],
                        reader["Email"],
                        reader["NationalId"]);
                }

                ClearCustomerFields();
                ApplyCustomerSearch();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load customers: " + ex.Message);
            }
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
            return AppPage.Customers;
        }

        // =====================================
        // RESPONSIVE LAYOUT
        // =====================================

        private void ApplyResponsiveLayout()
        {
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MinimumSize = new Size(1100, 750);
            this.StartPosition = FormStartPosition.CenterScreen;

            panel1.Dock = DockStyle.Left;
            panel1.Width = 400;

            int contentLeft = panel1.Right + 22;
            int contentWidth = Math.Max(400, ClientSize.Width - contentLeft - 22);
            int headerHeight = 140;
            int infoTop = headerHeight + 18;
            bool compact = contentWidth < 1120;

            pnlHeader.SetBounds(
                panel1.Right, 0, ClientSize.Width - panel1.Right, headerHeight);
            pnlHeader.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            int infoHeight = compact ? 252 : 205;
            pnlCustomerInfo.SetBounds(contentLeft, infoTop, contentWidth, infoHeight);
            pnlCustomerInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblCustomerInfo.Location = new Point(20, 14);

            int innerLeft = 20;
            int innerWidth = pnlCustomerInfo.ClientSize.Width - 40;
            int columnCount = compact ? 2 : 4;
            int columnGap = compact ? 18 : 20;
            int columnWidth = (innerWidth - columnGap * (columnCount - 1)) / columnCount;
            Control[] fieldLabels = { lblFullName, lblPhone, lblEmail, lblNationalID };
            Control[] fieldInputs = { txtFullName, txtPhone, txtEmail, txtNationalID };

            for (int i = 0; i < fieldLabels.Length; i++)
            {
                int row = compact ? i / 2 : 0;
                int column = compact ? i % 2 : i;
                int x = innerLeft + column * (columnWidth + columnGap);
                int labelY = compact ? 52 + row * 61 : 58;

                fieldLabels[i].Location = new Point(x, labelY);
                fieldInputs[i].SetBounds(x, labelY + 24, columnWidth, 32);
                fieldLabels[i].Anchor = AnchorStyles.Top | AnchorStyles.Left;
                fieldInputs[i].Anchor = AnchorStyles.Top | AnchorStyles.Left;
            }

            Button[] actionButtons = { btnAdd, btnUpdate, btnDelete, btnClear };
            int actionGap = 12;
            int actionWidth = 130;
            int actionGroupWidth = actionButtons.Length * actionWidth +
                (actionButtons.Length - 1) * actionGap;
            int actionX = Math.Max(20, (pnlCustomerInfo.ClientSize.Width - actionGroupWidth) / 2);
            int actionY = compact ? 194 : 137;

            for (int i = 0; i < actionButtons.Length; i++)
            {
                actionButtons[i].SetBounds(
                    actionX + i * (actionWidth + actionGap), actionY, actionWidth, 38);
                actionButtons[i].Anchor = AnchorStyles.Top | AnchorStyles.Left;
            }

            int listTop = infoTop + infoHeight + 14;
            int listHeight = Math.Max(220, ClientSize.Height - listTop - 20);
            pnlCustomersList.SetBounds(contentLeft, listTop, contentWidth, listHeight);
            pnlCustomersList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            lblCustomersList.TextAlign = ContentAlignment.MiddleLeft;
            if (compact)
            {
                lblCustomersList.SetBounds(18, 7, 230, 30);
                _customerSearchLabel.Location = new Point(18, 49);
                _customerSearchBox.SetBounds(88, 44, Math.Min(250, contentWidth - 285), 30);
                _customerCountLabel.SetBounds(contentWidth - 190, 45, 170, 28);
                dgvCustomers.SetBounds(8, 82, contentWidth - 16, listHeight - 90);
            }
            else
            {
                lblCustomersList.SetBounds(18, 7, 230, 30);
                _customerSearchLabel.Location = new Point(contentWidth - 488, 15);
                _customerSearchBox.SetBounds(contentWidth - 420, 10, 230, 30);
                _customerCountLabel.SetBounds(contentWidth - 175, 11, 155, 28);
                dgvCustomers.SetBounds(8, 46, contentWidth - 16, listHeight - 54);
            }

            dgvCustomers.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvCustomers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        }
        private void ClearCustomerFields()
        {
            txtFullName.Clear();
            txtPhone.Clear();
            txtEmail.Clear();
            txtNationalID.Clear();

            dgvCustomers.CurrentCell = null;
            dgvCustomers.ClearSelection();
            UpdateCustomerActionButtons();
        }

        private void pnlCustomerInfo_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}


