using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ECUS.ChildForm.ConfigApp
{
    public partial class CompanyInfo : Form
    {
        public CompanyInfo()
        {
            InitializeComponent();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void ListMICFrm_Load(object sender, EventArgs e)
        {
            // ... các init khác
            LoadDoanhNghiep();   // luôn lấy ID = 1
        }

        private void LoadDoanhNghiep()
        {
            try
            {
                var dt = ECUS.Library.Data.ExecuteDataTable(
                    "SELECT TOP 1 * FROM dbo.Company WITH (NOLOCK)" +
                    "JOIN users on users.company_id = Company.id" +
                    " WHERE Company.id = 1",
                    120,
                    CommandType.Text
                );

                if (dt.Rows.Count == 0)
                {
                    // chưa có bản ghi -> clear để nhập mới
                    ClearDoanhNghiepText();
                    return;
                }

                var r = dt.Rows[0];
                maDoanhNghieptxt.Text = Convert.ToString(r["MaDN"]);
                tenDoanhNghieptxt.Text = Convert.ToString(r["TenDN"]);
                maBuuChinhtxt.Text = Convert.ToString(r["MaBuuChinh"]);
                diaChitxt.Text = Convert.ToString(r["DiaChi"]);
                dienThoaitxt.Text = Convert.ToString(r["DienThoai"]);

                userCodeTXT.Text = Convert.ToString(r["user_code"]);
                TerminalIDTXT.Text = Convert.ToString(r["SoMayTram"]);
                
                LaDaiLyKhaiBaoHaiQuanChoDoanhNghiepCheckBox.Checked = Convert.ToBoolean(r["LaDaiLyKhaiBaoHaiQuanChoDoanhNghiep"]);
                HaiQuanKhaiBaoCodeCB.Text = Convert.ToString(r["HaiQuanKhaiBaoCode"]);
                HaiQuanKhaiBaoCodeTXT.Text = Convert.ToString(r["HaiQuanKhaiBaoString"]);
                BoPhanXuLyToKhaiNhapCB.Text = Convert.ToString(r["BoPhanXuLyToKhaiNhapString"]);
                BoPhanXuLyToKhaiNhapTXT.Text = Convert.ToString(r["BoPhanXuLyToKhaiNhap"]);   
                BoPhanXuLyToKhaiXuatCB.Text = Convert.ToString(r["BoPhanXuLyToKhaiXuatString"]);
                BoPhanXuLyToKhaiXuatTXT.Text = Convert.ToString(r["BoPhanXuLyToKhaiXuat"]);
                AccessKeyTXT.Text = Convert.ToString(r["KhoaTruyCap"]);
                PasswordTXT.Text = Convert.ToString(r["password"]);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Load Doanh nghiệp lỗi: " + ex.Message);
            }
        }


        private void ClearDoanhNghiepText()
        {
            maDoanhNghieptxt.Clear();
            tenDoanhNghieptxt.Clear();
            maBuuChinhtxt.Clear();
            diaChitxt.Clear();
            dienThoaitxt.Clear();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            // ====== VALIDATION căn bản ======
            var ma = maDoanhNghieptxt.Text.Trim();
            if (string.IsNullOrEmpty(ma))
            {
                MessageBox.Show("Mã doanh nghiệp không được để trống.");
                maDoanhNghieptxt.Focus();
                return;
            }

            // ====== Lấy dữ liệu từ UI ======
            var ten = tenDoanhNghieptxt.Text?.Trim() ?? "";
            var zip = maBuuChinhtxt.Text?.Trim() ?? "";
            var dc = diaChitxt.Text?.Trim() ?? "";
            var dt = dienThoaitxt.Text?.Trim() ?? "";

            var userCode = userCodeTXT.Text?.Trim() ?? "";
            var terminalId = TerminalIDTXT.Text?.Trim() ?? "";

            var laDaiLy = LaDaiLyKhaiBaoHaiQuanChoDoanhNghiepCheckBox.Checked;
            var haiQuanCode = HaiQuanKhaiBaoCodeCB.Text?.Trim() ?? "";
            var haiQuanStr = HaiQuanKhaiBaoCodeTXT.Text?.Trim() ?? "";

            var boPhanNhapStr = BoPhanXuLyToKhaiNhapCB.Text?.Trim() ?? "";
            var boPhanNhapCode = BoPhanXuLyToKhaiNhapTXT.Text?.Trim() ?? "";

            var boPhanXuatStr = BoPhanXuLyToKhaiXuatCB.Text?.Trim() ?? "";
            var boPhanXuatCode = BoPhanXuLyToKhaiXuatTXT.Text?.Trim() ?? "";

            var accessKey = AccessKeyTXT.Text?.Trim() ?? "";
            var password = PasswordTXT.Text ?? ""; // nếu để trống vẫn update thành trống

            // ====== SQL: Upsert Company (Id = 1) + Upsert 1 user của Company 1 ======
            string sql = @"
BEGIN TRY
    BEGIN TRAN;

    -- 1) COMPANY: nếu chưa có Id=1 thì INSERT, ngược lại UPDATE
    IF NOT EXISTS (SELECT 1 FROM dbo.Company WITH (UPDLOCK, HOLDLOCK) WHERE Id = 1)
    BEGIN
        INSERT INTO dbo.Company
        (
            Id, MaDN, TenDN, MaBuuChinh, DiaChi, DienThoai,
            LaDaiLyKhaiBaoHaiQuanChoDoanhNghiep,
            HaiQuanKhaiBaoCode, HaiQuanKhaiBaoString,
            BoPhanXuLyToKhaiNhapString, BoPhanXuLyToKhaiNhap,
            BoPhanXuLyToKhaiXuatString, BoPhanXuLyToKhaiXuat,
            KhoaTruyCap, NgayCapNhat
        )
        VALUES
        (
            1, @MaDN, @TenDN, @Zip, @DiaChi, @DienThoai,
            @LaDaiLy,
            @HaiQuanKhaiBaoCode, @HaiQuanKhaiBaoString,
            @BoPhanXuLyToKhaiNhapString, @BoPhanXuLyToKhaiNhap,
            @BoPhanXuLyToKhaiXuatString, @BoPhanXuLyToKhaiXuat,
            @KhoaTruyCap, GETDATE()
        );
    END
    ELSE
    BEGIN
        UPDATE dbo.Company
        SET MaDN=@MaDN,
            TenDN=@TenDN,
            MaBuuChinh=@Zip,
            DiaChi=@DiaChi,
            DienThoai=@DienThoai,
            LaDaiLyKhaiBaoHaiQuanChoDoanhNghiep=@LaDaiLy,
            HaiQuanKhaiBaoCode=@HaiQuanKhaiBaoCode,
            HaiQuanKhaiBaoString=@HaiQuanKhaiBaoString,
            BoPhanXuLyToKhaiNhapString=@BoPhanXuLyToKhaiNhapString,
            BoPhanXuLyToKhaiNhap=@BoPhanXuLyToKhaiNhap,
            BoPhanXuLyToKhaiXuatString=@BoPhanXuLyToKhaiXuatString,
            BoPhanXuLyToKhaiXuat=@BoPhanXuLyToKhaiXuat,
            KhoaTruyCap=@KhoaTruyCap,
            SoMayTram=@SoMayTram,
            NgayCapNhat=GETDATE()
        WHERE Id = 1;
    END

    -- 2) USERS: lấy 1 user thuộc company 1, nếu chưa có thì INSERT
    DECLARE @UserId INT = (
        SELECT TOP(1) id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE company_id = 1 ORDER BY id
    );

    IF @UserId IS NULL
    BEGIN
        INSERT INTO dbo.users (company_id, user_code, [password])
        VALUES (1, @UserCode, @Password);
    END
    ELSE
    BEGIN
        UPDATE dbo.users
        SET user_code = @UserCode,
            [password] = @Password
        WHERE id = @UserId;
    END

    COMMIT;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
END CATCH";

            try
            {
                ECUS.Library.Data.ExecuteNonQuery(
                    sql,
                    CommandType.Text,
                    // Company params
                    ECUS.Library.Data.P("@MaDN", ma, SqlDbType.NVarChar, 50),
                    ECUS.Library.Data.P("@TenDN", ten, SqlDbType.NVarChar, 200),
                    ECUS.Library.Data.P("@Zip", zip, SqlDbType.NVarChar, 20),
                    ECUS.Library.Data.P("@DiaChi", dc, SqlDbType.NVarChar, 500),
                    ECUS.Library.Data.P("@DienThoai", dt, SqlDbType.NVarChar, 50),
                    ECUS.Library.Data.P("@LaDaiLy", laDaiLy, SqlDbType.Bit),

                    ECUS.Library.Data.P("@HaiQuanKhaiBaoCode", haiQuanCode, SqlDbType.NVarChar, 50),
                    ECUS.Library.Data.P("@HaiQuanKhaiBaoString", haiQuanStr, SqlDbType.NVarChar, 200),

                    ECUS.Library.Data.P("@BoPhanXuLyToKhaiNhapString", boPhanNhapStr, SqlDbType.NVarChar, 200),
                    ECUS.Library.Data.P("@BoPhanXuLyToKhaiNhap", boPhanNhapCode, SqlDbType.NVarChar, 50),

                    ECUS.Library.Data.P("@BoPhanXuLyToKhaiXuatString", boPhanXuatStr, SqlDbType.NVarChar, 200),
                    ECUS.Library.Data.P("@BoPhanXuLyToKhaiXuat", boPhanXuatCode, SqlDbType.NVarChar, 50),

                    ECUS.Library.Data.P("@KhoaTruyCap", accessKey, SqlDbType.NVarChar, 200),

                    // Users params
                    ECUS.Library.Data.P("@UserCode", userCode, SqlDbType.NVarChar, 100),
                    ECUS.Library.Data.P("@SoMayTram", terminalId, SqlDbType.NVarChar, 50),
                    ECUS.Library.Data.P("@Password", password, SqlDbType.NVarChar, 255) // tùy DB: có thể là varbinary/hash
                );

                MessageBox.Show("Đã lưu thông tin doanh nghiệp & user.", "Lưu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                // Load lại để đồng bộ UI
                LoadDoanhNghiep();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lưu thất bại: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        private void CompanyInfo_Load(object sender, EventArgs e)
        {
            LoadDoanhNghiep();
        }
    }
}
