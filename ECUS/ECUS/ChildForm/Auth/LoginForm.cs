using DocumentFormat.OpenXml.Spreadsheet;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ECUS.ChildForm.Auth
{
    public partial class LoginForm : Form
    {
        public LoginForm()
        {
            InitializeComponent();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private bool auth(string user, string pass)
        {
            if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
                return false;

            // Dùng COUNT(1) để ExecuteScalar trả về một số, dễ xử lý
            string sql = @"
SELECT COUNT(1)
FROM dbo.users WITH (NOLOCK)
WHERE username = @u AND password = @p";

            var pUser = Library.Data.P("@u", user.Trim(), SqlDbType.NVarChar, 100);
            var pPass = Library.Data.P("@p", pass, SqlDbType.NVarChar, 200);

            var obj = Library.Data.ExecuteScalar(sql, CommandType.Text, pUser, pPass);
            int count = 0;
            try
            {
                count = Convert.ToInt32(obj ?? 0);
            }
            catch
            {
                count = 0;
            }

            return count > 0;
        }

private bool getUserInfo(string user, string pass)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
                return false;

            // Lấy đúng 1 record user hợp lệ
            string sql = @"
SELECT TOP (1) id, username, password, is_admin
FROM dbo.users WITH (NOLOCK)
WHERE username = @u AND password = @p";

            var pUser = Library.Data.P("@u", user.Trim(), SqlDbType.NVarChar, 100);
            var pPass = Library.Data.P("@p", pass, SqlDbType.NVarChar, 200);

            // >>> Khuyến cáo: dùng hàm trả về bảng/dòng thay vì ExecuteScalar cho SELECT *
            // Nếu lib của anh có ExecuteDataTable:
            DataTable dt = Library.Data.ExecuteDataTable(sql, 120, CommandType.Text, pUser, pPass);
            if (dt == null || dt.Rows.Count == 0)
                return false;

            DataRow r = dt.Rows[0];

            // Gán vào Properties.Settings
            Properties.Settings.Default.username = r["username"]?.ToString();
            Properties.Settings.Default.password = r["password"]?.ToString();
                Properties.Settings.Default.is_login = true;
            Properties.Settings.Default.is_admin = Convert.ToBoolean( r["is_admin"]);

                // (Tuỳ chọn) lưu cả UserId nếu anh có key trong Settings
                // Properties.Settings.Default.UserId = Convert.ToInt32(r["id"]);

                Properties.Settings.Default.Save();

            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Lỗi lấy thông tin người dùng: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }



    private void doLogin()
        {
            string username= txtUsername.Text;
            string password = txtPassword.Text;
            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBox.Show("Vui lòng nhập tên truy nhập.", "Thiếu thông tin",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtUsername.Focus();
                return;
            }
            if (string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Vui lòng nhập mật khẩu.", "Thiếu thông tin",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            var isLogin = auth(username, password);
            if (!isLogin)
            {
                MessageBox.Show("Sai tên đăng nhập hoặc mật khẩu", "Thông tin sai",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                getUserInfo(username, password);
                MessageBox.Show("Đăng nhập thành công", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            doLogin();
        }

    }
}
