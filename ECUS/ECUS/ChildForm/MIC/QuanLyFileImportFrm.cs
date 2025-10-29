using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ECUS.ChildForm.MIC
{
    public partial class QuanLyFileImportFrm : Form
    {
        private const string IMPORT_LOG_TABLE = "dbo.FileImport";        // Bảng log import
        private const string IMPORTED_DATA_TABLE = "dbo.MIC29_Import";
        public QuanLyFileImportFrm()
        {
            InitializeComponent();
            btnDelete.Enabled = false;

            // Đăng ký events
            dgvImportLog.SelectionChanged += DgvImportLog_SelectionChanged;
            dgvImportLog.CellDoubleClick += DgvImportLog_CellDoubleClick;
        }

        private void ConfigureDataGridView()
        {
            dgvImportLog.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvImportLog.MultiSelect = true;
            dgvImportLog.ReadOnly = true;
            dgvImportLog.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvImportLog.AllowUserToAddRows = false;
        }

        private void DgvImportLog_SelectionChanged(object sender, EventArgs e)
        {
            bool hasSelection = dgvImportLog.SelectedRows.Count > 0;
            btnDelete.Enabled = hasSelection;
        }

        private void DgvImportLog_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                ViewImportDetails();
            }
        }

        private void LoadImportLog()
        {
            try
            {
                Cursor = Cursors.WaitCursor;

                string sql = @"
                    SELECT 
                        il.id,
                        il.FileName,
                        il.Path,
                        il.ImportedAt,
                        COUNT(id2.Id) AS RecordCount
                    FROM " + IMPORT_LOG_TABLE + @" il
                    LEFT JOIN " + IMPORTED_DATA_TABLE + @" id2 ON il.Id = id2.FileId
                    GROUP BY il.id, il.FileName, il.Path, il.ImportedAt
                    ORDER BY il.ImportedAt DESC";

                DataTable dt = ECUS.Library.Data.ExecuteDataTable(sql, 30);
                dgvImportLog.DataSource = dt;

                // Ẩn cột Id
                if (dgvImportLog.Columns["Id"] != null)
                    dgvImportLog.Columns["Id"].Visible = false;

                // Đặt tên cột hiển thị
                if (dgvImportLog.Columns["FileName"] != null)
                    dgvImportLog.Columns["FileName"].HeaderText = "Tên File";

                if (dgvImportLog.Columns["Path"] != null)
                    dgvImportLog.Columns["Path"].HeaderText = "Đường Dẫn";

                if (dgvImportLog.Columns["ImportedAt"] != null)
                {
                    dgvImportLog.Columns["ImportedAt"].HeaderText = "Ngày Import";
                    dgvImportLog.Columns["ImportedAt"].DefaultCellStyle.Format = "dd/MM/yyyy HH:mm:ss";
                }

                if (dgvImportLog.Columns["RecordCount"] != null)
                {
                    dgvImportLog.Columns["RecordCount"].HeaderText = "Số Record";
                    dgvImportLog.Columns["RecordCount"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    dgvImportLog.Columns["RecordCount"].DefaultCellStyle.Format = "N0";
                }

                // Hiển thị tổng số file
                lblTotalFiles.Text = $"Tổng số file: {dt.Rows.Count}";

                // Tính tổng record
                int totalRecords = dt.AsEnumerable().Sum(row => row.Field<int>("RecordCount"));
                lblTotalRecords.Text = $"Tổng số record: {totalRecords:N0}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi tải dữ liệu: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void btnView_Click(object sender, EventArgs e)
        {
            ViewImportDetails();
        }

        private void ViewImportDetails()
        {
            if (dgvImportLog.SelectedRows.Count != 1)
                return;

            try
            {
                int importLogId = Convert.ToInt32(dgvImportLog.SelectedRows[0].Cells["Id"].Value);
                string fileName = dgvImportLog.SelectedRows[0].Cells["FileName"].Value?.ToString();
                string filePath = dgvImportLog.SelectedRows[0].Cells["FilePath"].Value?.ToString();
                DateTime importedAt = Convert.ToDateTime(dgvImportLog.SelectedRows[0].Cells["ImportedAt"].Value);
                int recordCount = Convert.ToInt32(dgvImportLog.SelectedRows[0].Cells["RecordCount"].Value);

                // Lấy dữ liệu đã import
                string sql = $@"
                    SELECT * 
                    FROM {IMPORTED_DATA_TABLE} 
                    WHERE FileId = @ImportLogId
                    ORDER BY Id";

                DataTable dt = ECUS.Library.Data.ExecuteDataTable(sql, 30, CommandType.Text,
                    ECUS.Library.Data.P("@ImportLogId", importLogId, SqlDbType.Int));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi xem chi tiết: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void QuanLyFileImportFrm_Load(object sender, EventArgs e)
        {
            ConfigureDataGridView();
            LoadImportLog();
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (dgvImportLog.SelectedRows.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn file cần xóa!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                // Lấy danh sách ID và tổng số record
                var selectedFiles = dgvImportLog.SelectedRows.Cast<DataGridViewRow>()
                    .Select(row => new
                    {
                        Id = Convert.ToInt32(row.Cells["Id"].Value),
                        FileName = row.Cells["FileName"].Value?.ToString(),
                        RecordCount = Convert.ToInt32(row.Cells["RecordCount"].Value)
                    }).ToList();

                int totalRecords = selectedFiles.Sum(f => f.RecordCount);

                // Xác nhận xóa
                string message = selectedFiles.Count == 1
                    ? $"Bạn có chắc chắn muốn xóa file:\n\n" +
                      $"• {selectedFiles[0].FileName}\n" +
                      $"• {selectedFiles[0].RecordCount:N0} record\n\n" +
                      $"Hành động này KHÔNG THỂ hoàn tác!"
                    : $"Bạn có chắc chắn muốn xóa {selectedFiles.Count} file đã chọn?\n\n" +
                      $"• Tổng {totalRecords:N0} record sẽ bị xóa\n" +
                      $"• Hành động này KHÔNG THỂ hoàn tác!";

                DialogResult result = MessageBox.Show(message, "⚠️ Cảnh Báo",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                if (result == DialogResult.Yes)
                {
                    Cursor = Cursors.WaitCursor;

                    int deletedFiles = 0;
                    int deletedRecords = 0;

                    foreach (var file in selectedFiles)
                    {
                        // Xóa trong transaction để đảm bảo toàn vẹn dữ liệu
                        ECUS.Library.Data.ExecuteInTransaction((cn, tx) =>
                        {
                            // 1. Xóa tất cả record của file này
                            string sqlDeleteRecords = $"DELETE FROM {IMPORTED_DATA_TABLE} WHERE FileId = @ImportLogId";
                            using (var cmd = new SqlCommand(sqlDeleteRecords, cn))
                            {
                                cmd.Transaction = tx;
                                cmd.Parameters.AddWithValue("@ImportLogId", file.Id);
                                int affected = cmd.ExecuteNonQuery();
                                deletedRecords += affected;
                            }

                            // 2. Xóa log import
                            string sqlDeleteLog = $"DELETE FROM {IMPORT_LOG_TABLE} WHERE Id = @Id";
                            using (var cmd = new SqlCommand(sqlDeleteLog, cn))
                            {
                                cmd.Transaction = tx;
                                cmd.Parameters.AddWithValue("@Id", file.Id);
                                cmd.ExecuteNonQuery();
                                deletedFiles++;
                            }
                        });
                    }


                    MessageBox.Show(
                        $"✅ Xóa thành công!\n\n" +
                        $"• {deletedFiles} file\n" +
                        $"• {deletedRecords:N0} record",
                        "Thành Công",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);

                    // Refresh lại danh sách
                    LoadImportLog();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Lỗi khi xóa: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        

        // Xóa bằng phím Delete
        private void dgvImportLog_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && btnDelete.Enabled)
            {
                btnDelete_Click(sender, e);
                e.Handled = true;
            }
        }
    

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            LoadImportLog();
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
           
            if (dgvImportLog.DataSource is DataTable dt)
            {
                string searchText = txtSearch.Text.Trim();

                if (string.IsNullOrEmpty(searchText))
                {
                    dt.DefaultView.RowFilter = string.Empty;
                }
                else
                {
                    dt.DefaultView.RowFilter = $"FileName LIKE '%{searchText.Replace("'", "''")}%' OR " +
                                              $"Path LIKE '%{searchText.Replace("'", "''")}%'";
                }
        }
    }
    }
}
