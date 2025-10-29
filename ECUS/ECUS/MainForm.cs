using ECUS.ChildForm.Auth;
using ECUS.ChildForm.ConfigApp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClosedXML.Excel;
using System.Data.SqlClient;
using System.IO;
using ECUS.ChildForm.MIC;

namespace ECUS
{
    public partial class MainForm : Form
    {
        public MainForm(ChildForm.MIC.ListMICFrm ListMIC)
        {
            InitializeComponent();
            this.IsMdiContainer = true;
        }

        public void childFormShow()
        {
            pictureBox1.Visible = false;
        }

        public void childFormHide()
        {
            pictureBox1.Visible = true;
        }

        private void listMICToolStripMenuItem_Click(object sender, EventArgs e)
        {
            childFormShow();
            var f = new ChildForm.MIC.ListMICFrm{ MdiParent = this };
            f.Show();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            LoginForm f = new LoginForm();
            f.ShowDialog();
            LoadDoanhNghiep();
        }

        private void thôngTinDoanhNghiệpToolStripMenuItem_Click(object sender, EventArgs e)
        {
            childFormShow();
            var f = new CompanyInfo { MdiParent = this };
            f.Show();
        }

        private void tsmFileImport_Click(object sender, EventArgs e)
        {
            childFormShow();
            var f = new QuanLyFileImportFrm { MdiParent = this };
            f.Show();
        }

        private void LoadDoanhNghiep()
        {
            try
            {
                var dt = ECUS.Library.Data.ExecuteDataTable(
                    "SELECT TOP 1 * FROM dbo.Company WITH (NOLOCK) WHERE id = 1",
                    120,
                    CommandType.Text
                );

                if (dt.Rows.Count == 0)
                {
                    // chưa có bản ghi -> clear để nhập mới
                    return;
                }

                var r = dt.Rows[0];
                tenDoanhNghieptoolStripStatusLabel.Text = "Doanh nghiệp sử dụng: "+ Convert.ToString(r["TenDN"]);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Load Doanh nghiệp lỗi: " + ex.Message);
            }
        }
    }
}
