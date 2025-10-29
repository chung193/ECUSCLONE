using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;        // ← Thêm dòng này (cho Size, Font)

namespace ECUS.ChildForm.MIC
{
    public partial class ListMICFrm : Form
    {
        private BindingSource _bs = new BindingSource();
        private readonly Dictionary<TextBox, string> _tbMap = new Dictionary<TextBox, string>();
        private Timer _debounce;

        // Paging state
        private int _pageIndex = 1;        // trang hiện tại (1-based)
        private int _pageSize = 100;       // số dòng mỗi trang
        private long _totalRows = 0;       // tổng số bản ghi
        private int TotalPages => (int)Math.Ceiling((_totalRows * 1.0) / _pageSize);

        // ====== FILTER STATE (đẩy xuống SQL) ======
        private DateTime? _filterFrom = null;      // inclusive by day (>= @from)
        private DateTime? _filterTo = null;        // inclusive by day (<= @to)
        private string _keyword = null;            // tìm SoToKhai/MAWB/HAWB
        private string _phanLuong = null;          // "Xanh" | "Vàng" | "Đỏ" | null
        private string _periodKey = null;          // key của combobox thời gian

        private bool _suppressPickerEvent = false;

        public ListMICFrm()
        {
            InitializeComponent();
        }

        // --- Parse ngày day-first (d/M/yyyy), ưu tiên DateTime & OADate, sau đó regex d/M/yyyy ---
        // Luôn hiểu "d/M/yyyy" (day-first), kể cả khi Excel hiển thị kiểu khác.
        // Hỗ trợ: DateTime cell, OADate number, text "2/9/2025", "02/09/2025", "2-9-2025".
        private static bool TryParseExcelDate_DMY(IXLCell cell, out DateTime date)
        {
            date = default;

            // Bỏ qua Excel DateTime và OADate - chỉ parse text theo d/M/yyyy
            // Vì Excel có thể hiểu sai 2/9/2025 là Feb 9 (M/d) thay vì Sept 2 (d/M)

            // Lấy chuỗi text từ cell (bất kể kiểu dữ liệu)
            var s = cell.GetString();
            if (string.IsNullOrWhiteSpace(s)) return false;

            s = s.Trim()
                 .Replace("\u00A0", " ")
                 .Replace('\u2013', '-')  // en dash
                 .Replace('\u2014', '-')  // em dash
                 .Replace('\u2212', '-')  // minus sign
                 .Replace('-', '/');      // đồng nhất dùng '/'

            // Bóc "d/M/yyyy" ở đầu chuỗi (bỏ phần giờ sau đó nếu có)
            var m = System.Text.RegularExpressions.Regex.Match(s, @"^\s*(\d{1,2})/(\d{1,2})/(\d{4})");
            if (!m.Success) return false;

            int d = int.Parse(m.Groups[1].Value);  // ngày
            int M = int.Parse(m.Groups[2].Value);  // tháng
            int y = int.Parse(m.Groups[3].Value);  // năm

            // DateTime constructor: new DateTime(year, month, day)
            try { date = new DateTime(y, M, d); return true; }
            catch { return false; }
        }


        private static string CleanString(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
            {
                if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= ' ')
                    sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        private DataTable CreateSchemaForBulk()
        {
            var dt = new DataTable("MIC29");

            dt.Columns.Add("STT", typeof(int));
            dt.Columns.Add("MAWB", typeof(string));
            dt.Columns.Add("HAWB", typeof(string));
            dt.Columns.Add("MaLoaiHinh", typeof(string));
            dt.Columns.Add("MaPhanLoaiHH", typeof(string));
            dt.Columns.Add("MaPhuongThucVC", typeof(string));
            dt.Columns.Add("MaNguoiNK", typeof(string));
            dt.Columns.Add("TenNguoiNK", typeof(string));
            dt.Columns.Add("DiaChiNguoiNK", typeof(string));
            dt.Columns.Add("SdtNguoiNK", typeof(string));
            dt.Columns.Add("MaBuuChinh", typeof(string));
            dt.Columns.Add("DiaChiXuat", typeof(string));
            dt.Columns.Add("MaNuocXX", typeof(string));
            dt.Columns.Add("SoLuong6", typeof(string));
            dt.Columns.Add("MaDVT4", typeof(string));
            dt.Columns.Add("TongTLGross8", typeof(string));
            dt.Columns.Add("MaDVTTLGross3", typeof(string));
            dt.Columns.Add("MaDiaDiemLuuKho", typeof(string));
            dt.Columns.Add("MaPhuongTienVC", typeof(string));
            dt.Columns.Add("TenPhuongTien", typeof(string));
            dt.Columns.Add("NgayHangDen", typeof(DateTime));
            dt.Columns.Add("MaDiaDiemDoHang", typeof(string));
            dt.Columns.Add("TriGiaDonHang", typeof(string));
            dt.Columns.Add("TienTeDonHang", typeof(string));
            dt.Columns.Add("TriGiaHQ", typeof(string));
            dt.Columns.Add("TienTeHQ", typeof(string));
            dt.Columns.Add("NguoiNopThue", typeof(string));
            dt.Columns.Add("MaThoiHanNopThue", typeof(string));
            dt.Columns.Add("MaNganHangBL", typeof(string));
            dt.Columns.Add("NamPHBaoLanh", typeof(string));
            dt.Columns.Add("KyHieuCTBaoLanh", typeof(string));
            dt.Columns.Add("SoCTBaoLanh", typeof(string));
            dt.Columns.Add("GhiChu", typeof(string));
            dt.Columns.Add("STTDongHH", typeof(string));
            dt.Columns.Add("MaSoHH", typeof(string));
            dt.Columns.Add("ThueSuat", typeof(string));
            dt.Columns.Add("MoTaHH", typeof(string));
            dt.Columns.Add("MaNuocXXu", typeof(string));
            dt.Columns.Add("MaBieuThueNK", typeof(string));
            dt.Columns.Add("SoLuong", typeof(string));
            dt.Columns.Add("MaDVT", typeof(string));
            dt.Columns.Add("SoTienNT", typeof(string));
            dt.Columns.Add("MaNT", typeof(string));
            dt.Columns.Add("DonGiaHD", typeof(string));
            dt.Columns.Add("TienTeDonGia", typeof(string));
            dt.Columns.Add("DonViDonGia", typeof(string));
            dt.Columns.Add("TriGiaTinhThue", typeof(string));
            dt.Columns.Add("MaMienThueNK", typeof(string));
            dt.Columns.Add("MaThueVAT", typeof(string));
            dt.Columns.Add("MaMienVAT", typeof(string));
            dt.Columns.Add("TienGiamVAT", typeof(string));
            dt.Columns.Add("MaThueMT", typeof(string));
            dt.Columns.Add("MaMienMT", typeof(string));
            dt.Columns.Add("TienGiamMT", typeof(string));
            dt.Columns.Add("MaThueTV", typeof(string));
            dt.Columns.Add("MaMienTV", typeof(string));
            dt.Columns.Add("TienGiamTV", typeof(string));
            dt.Columns.Add("MaThueTTDB", typeof(string));
            dt.Columns.Add("MaMienTTDB", typeof(string));
            dt.Columns.Add("TienGiamTTDB", typeof(string));
            dt.Columns.Add("MaThueCBPG", typeof(string));
            dt.Columns.Add("MaMienCBPG", typeof(string));
            dt.Columns.Add("TienGiamCBPG", typeof(string));
            dt.Columns.Add("MaDaiLy", typeof(string));
            dt.Columns.Add("LoaiChuThe", typeof(string));
            dt.Columns.Add("NgayDangKi", typeof(DateTime));
            dt.Columns.Add("SoToKhai", typeof(string));
            dt.Columns.Add("TrangThai", typeof(string));
            dt.Columns.Add("PhanLuong", typeof(string));
            dt.Columns.Add("NgayThongQuan", typeof(DateTime));
            dt.Columns.Add("MaHaiQuan", typeof(string));
            dt.Columns.Add("NgayTao", typeof(DateTime));
            dt.Columns.Add("FileId", typeof(int)); // NEW

            return dt;
        }

        // Tạo bản ghi FileImport và trả về Id
        private int InsertFileImportAndGetId(string fileName, string fullPath)
        {
            const string sql = @"
INSERT INTO dbo.FileImport (FileName, [Path], ImportedAt)
VALUES (@n, @p, SYSUTCDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS INT);";

            var idObj = ECUS.Library.Data.ExecuteScalar(
                sql,
                CommandType.Text,
                ECUS.Library.Data.P("@n", fileName, SqlDbType.NVarChar),
                ECUS.Library.Data.P("@p", fullPath, SqlDbType.NVarChar)
            );

            return Convert.ToInt32(idObj);
        }

        // ===== Single-file import =====
        public void ImportExcel()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Filter = "Excel (*.xlsx)|*.xlsx";
                ofd.Title = "Chọn file Excel MIC29";

                if (ofd.ShowDialog() != DialogResult.OK) return;

                var staging = CreateSchemaForBulk();
                var errors = new List<string>();
                int imported = 0;
                int skipped = 0;  // ← Thêm biến đếm số dòng bỏ qua
                int sttAuto = 1;
                var importAt = DateTime.Now;

                var fileName = Path.GetFileName(ofd.FileName);
                var filePath = ofd.FileName;
                int fileId;

                try
                {
                    fileId = InsertFileImportAndGetId(fileName, filePath);
                }
                catch (Exception exIns)
                {
                    MessageBox.Show("Không ghi được FileImport: " + exIns.Message,
                        "Import", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var headerMapRaw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "N_MAWB (20)", "MAWB" },
            { "N_HAWB (20)", "HAWB" },
            { "Mã loại hình", "MaLoaiHinh" },
            { "Mã phân loại hàng hóa (1)", "MaPhanLoaiHH" },
            { "Mã hiệu phương thức vận chuyển (1)", "MaPhuongThucVC" },
            { "Mã người nhập khẩu (13)", "MaNguoiNK" },
            { "Tên người nhập khẩu (100)", "TenNguoiNK" },
            { "Địa chỉ người nhập khẩu (100)", "DiaChiNguoiNK" },
            { "SDT_NHAP (20)", "SdtNguoiNK" },
            { "Mã bưu chính (7)", "MaBuuChinh" },
            { "DIACHI_XUAT", "DiaChiXuat" },
            { "Mã Nước_XX", "MaNuocXX" },
            { "Số lượng (6)", "SoLuong6" },
            { "Mã đơn vị tính (4)", "MaDVT4" },
            { "Tổng trọng lượng hàng (Gross) (8)", "TongTLGross8" },
            { "Mã đơn vị tính trọng lượng (Gross) (3)", "MaDVTTLGross3" },
            { "Mã địa điểm lưu kho hàng chờ thông quan dự kiến", "MaDiaDiemLuuKho" },
            { "Mã phương tiện vận chuyển", "MaPhuongTienVC" },
            { "Tên tầu (máy bay) chở hàng", "TenPhuongTien" },
            { "Ngày hàng đến", "NgayHangDen" },
            { "Mã địa điểm dỡ hàng (6)", "MaDiaDiemDoHang" },
            { "Trị giá đơn hàng (20)", "TriGiaDonHang" },
            { "Mã đồng tiền của đơn hàng(3)", "TienTeDonHang" },
            { "Trị giá khai báo hải quan (20)", "TriGiaHQ" },
            { "Mã đồng tiền của trị giá hải quan(3)", "TienTeHQ" },
            { "Người nộp thuế", "NguoiNopThue" },
            { "Mã xác định thời hạn nộp thuế", "MaThoiHanNopThue" },
            { "Mã ngân hàng bảo lãnh", "MaNganHangBL" },
            { "Năm phát hành bảo lãnh", "NamPHBaoLanh" },
            { "Kí hiệu chứng từ bảo lãnh", "KyHieuCTBaoLanh" },
            { "Số chứng từ bảo lãnh", "SoCTBaoLanh" },
            { "Phần ghi chú", "GhiChu" },
            { "Số thứ tự dòng hàng hóa (2)", "STTDongHH" },
            { "Mã số hàng hóa", "MaSoHH" },
            { "Thuế suất", "ThueSuat" },
            { "Mô tả hàng hóa (200)", "MoTaHH" },
            { "Mã nước xuất xứ", "MaNuocXXu" },
            { "Mã biểu thuế nhập khẩu", "MaBieuThueNK" },
            { "Số lượng", "SoLuong" },
            { "Mã đơn vị tính", "MaDVT" },
            { "Số tiền thành toán nguyên tệ", "SoTienNT" },
            { "Mã nguyên tệ", "MaNT" },
            { "Đơn giá hóa đơn", "DonGiaHD" },
            { "Mã đồng tiền của đơn giá hóa đơn", "TienTeDonGia" },
            { "Đơn vị của đơn giá hóa đơn và số lượng", "DonViDonGia" },
            { "Trị giá tính thuế", "TriGiaTinhThue" },
            { "Mã miễn thuế nhập khẩu", "MaMienThueNK" },
            { "Mã áp dụng thuế suấ (VAT)", "MaThueVAT" },
            { "Mã miễn / Giảm / Không chịu thuế (VAT)", "MaMienVAT" },
            { "Số tiền giảm thuế và thu khác (VAT)", "TienGiamVAT" },
            { "Mã áp dụng thuế suấ (Môi trường)", "MaThueMT" },
            { "Mã miễn / Giảm / Không chịu thuế Môi trường", "MaMienMT" },
            { "Số tiền giảm thuế và thu khác Môi trường", "TienGiamMT" },
            { "Mã áp dụng thuế suấ (tự vệ)", "MaThueTV" },
            { "Mã miễn / Giảm / Không chịu thuế  (tự vệ)", "MaMienTV" },
            { "Số tiền giảm thuế và thu khác  (tự vệ)", "TienGiamTV" },
            { "Mã áp dụng thuế suất (TTDB)", "MaThueTTDB" },
            { "Mã miễn / Giảm / Không chịu thuế (TTDB)", "MaMienTTDB" },
            { "Số tiền giảm thuế và thu khác(TTDB)", "TienGiamTTDB" },
            { "Mã áp dụng thuế suất (chống bán phá giá)", "MaThueCBPG" },
            { "Mã miễn / Giảm / Không chịu thuế chống bán phá giá", "MaMienCBPG" },
            { "Số tiền giảm thuế và thu khác chống bán phá giá", "TienGiamCBPG" },
            { "Mã Đại Lý", "MaDaiLy" },
            { "CANHAN_TOCHUC(1)", "LoaiChuThe" },
            { "Số tờ khai", "SoToKhai" },
            { "Ngày đăng kí", "NgayDangKi" },
            { "Trạng Thái", "TrangThai" },
            { "Phân luồng", "PhanLuong" },
            { "Ngày thông quan", "NgayThongQuan" },
            { "Mã hải quan", "MaHaiQuan" },
        };

                Func<string, string> Normalize = s =>
                {
                    if (s == null) return "";
                    s = s.Trim();
                    s = Regex.Replace(s, @"\s+", " ");
                    s = s.Replace(" (", " (").Replace(") ", ")");
                    return s;
                };
                var headerMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in headerMapRaw) headerMap[Normalize(kv.Key)] = kv.Value;

                try
                {
                    using (var wb = new ClosedXML.Excel.XLWorkbook(ofd.FileName))
                    {
                        var ws = wb.Worksheets.FirstOrDefault(x =>
                                      string.Equals(x.Name, "MIC29", StringComparison.OrdinalIgnoreCase))
                                 ?? wb.Worksheets.Worksheet(1);

                        int searchTop = Math.Min(10, ws.LastRowUsed().RowNumber());
                        int bestHeaderRow = 0, bestScore = -1, bestLastCol = 0;

                        for (int r = 1; r <= searchTop; r++)
                        {
                            var row = ws.Row(r);
                            if (row == null) continue;

                            int lastCol = ws.LastColumnUsed().ColumnNumber();
                            int score = 0;
                            for (int c = 1; c <= lastCol; c++)
                            {
                                var hdr = Normalize(row.Cell(c).GetString());
                                if (string.IsNullOrEmpty(hdr)) continue;
                                if (headerMap.ContainsKey(hdr)) score++;
                            }
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestHeaderRow = r;
                                bestLastCol = lastCol;
                            }
                        }

                        if (bestHeaderRow == 0 || bestScore <= 0)
                        {
                            MessageBox.Show("Không xác định được dòng header hợp lệ.", "Import",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        var headerRow = ws.Row(bestHeaderRow);
                        int colCount = bestLastCol;

                        var colMap = new Dictionary<int, string>();
                        for (int c = 1; c <= colCount; c++)
                        {
                            string h = Normalize(headerRow.Cell(c).GetString());
                            if (string.IsNullOrEmpty(h)) continue;

                            if (headerMap.TryGetValue(h, out string dest) && staging.Columns.Contains(dest))
                                colMap[c] = dest;
                        }

                        // Cột ngày
                        var dateCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "NgayHangDen", "NgayDangKi", "NgayThongQuan"
                };

                        int startRow = bestHeaderRow + 1;
                        int lastRow = ws.RangeUsed().RangeAddress.LastAddress.RowNumber;

                        sttAuto = 1;
                        for (int r = startRow; r <= lastRow; r++)
                        {
                            try
                            {
                                var row = ws.Row(r);

                                // ===== VALIDATION: Đọc HAWB và MAWB trước =====
                                string hawbValue = null;
                                string mawbValue = null;

                                foreach (var kv in colMap)
                                {
                                    string dest = kv.Value;
                                    if (dest == "HAWB")
                                    {
                                        hawbValue = row.Cell(kv.Key).GetString()?.Trim();
                                        hawbValue = CleanString(hawbValue);
                                    }
                                    else if (dest == "MAWB")
                                    {
                                        mawbValue = row.Cell(kv.Key).GetString()?.Trim();
                                        mawbValue = CleanString(mawbValue);
                                    }
                                }

                                // Kiểm tra HAWB và MAWB: bỏ qua nếu rỗng hoặc chỉ có 1 ký tự
                                bool hawbInvalid = string.IsNullOrWhiteSpace(hawbValue) || hawbValue.Length <= 1;
                                bool mawbInvalid = string.IsNullOrWhiteSpace(mawbValue) || mawbValue.Length <= 1;

                                // Nếu 1 trong 2 (hoặc cả 2) không hợp lệ -> bỏ qua hàng này
                                if (hawbInvalid || mawbInvalid)
                                {
                                    skipped++;
                                    string reason = "";
                                    if (hawbInvalid && mawbInvalid)
                                        reason = "HAWB và MAWB đều rỗng/<=1 ký tự";
                                    else if (hawbInvalid)
                                        reason = $"HAWB rỗng/<=1 ký tự (MAWB='{mawbValue}')";
                                    else
                                        reason = $"MAWB rỗng/<=1 ký tự (HAWB='{hawbValue}')";

                                    errors.Add($"Dòng {r}: BỎ QUA - {reason}");
                                    continue; // Bỏ qua hàng này, không lưu
                                }

                                // ===== Nếu hợp lệ -> Tiếp tục xử lý =====
                                var dr = staging.NewRow();
                                dr["NgayTao"] = importAt;
                                dr["FileId"] = fileId;

                                int? sttFromFile = null;
                                foreach (var kv in colMap)
                                {
                                    if (kv.Value == "STT")
                                    {
                                        var s = row.Cell(kv.Key).GetString().Trim();
                                        if (int.TryParse(s, out var n)) sttFromFile = n;
                                        break;
                                    }
                                }
                                dr["STT"] = sttFromFile.HasValue ? (object)sttFromFile.Value : sttAuto;

                                foreach (var kv in colMap)
                                {
                                    int excelCol = kv.Key;
                                    string dest = kv.Value;
                                    if (dest == "STT") continue;

                                    var cell = row.Cell(excelCol);

                                    if (dateCols.Contains(dest))
                                    {
                                        if (TryParseExcelDate_DMY(cell, out DateTime d))
                                            dr[dest] = d;
                                        else
                                            dr[dest] = DBNull.Value;
                                    }
                                    else
                                    {
                                        var s = cell.GetString()?.Trim();
                                        s = CleanString(s);
                                        dr[dest] = string.IsNullOrEmpty(s) ? (object)DBNull.Value : s;
                                    }
                                }

                                staging.Rows.Add(dr);
                                sttAuto++;
                                imported++;
                            }
                            catch (Exception exRow)
                            {
                                errors.Add("Dòng " + r + ": LỖI - " + exRow.Message);
                            }
                        }
                    }

                    // Bulk copy
                    ECUS.Library.Data.ExecuteInTransaction((cn, tx) =>
                    {
                        using (var bulk = new SqlBulkCopy(cn, SqlBulkCopyOptions.Default, tx))
                        {
                            bulk.DestinationTableName = "dbo.MIC29_Import";
                            bulk.BatchSize = 5000;
                            bulk.BulkCopyTimeout = 0;

                            var destCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            using (var cmd = new SqlCommand("SELECT TOP 0 * FROM dbo.MIC29_Import", cn, tx))
                            using (var rdr = cmd.ExecuteReader(CommandBehavior.SchemaOnly))
                            {
                                var schema = rdr.GetSchemaTable();
                                foreach (DataRow row in schema.Rows)
                                    destCols.Add(row["ColumnName"].ToString());
                            }

                            foreach (DataColumn sc in staging.Columns)
                                if (destCols.Contains(sc.ColumnName))
                                    bulk.ColumnMappings.Add(sc.ColumnName, sc.ColumnName);

                            bulk.WriteToServer(staging);
                        }
                    });

                    // refresh
                    RefreshAndGoFirstPage();

                    // Thông báo kết quả chi tiết
                    string message = $"✅ Import hoàn tất!\n\n" +
                                   $"• Đã import: {imported} dòng\n" +
                                   $"• Bỏ qua: {skipped} dòng (HAWB/MAWB không hợp lệ)\n" +
                                   $"• Lỗi khác: {errors.Count(e => !e.Contains("BỎ QUA"))} dòng";

                    MessageBox.Show(message, "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (errors.Count > 0)
                    {
                        var errorSummary = string.Join(Environment.NewLine, errors.Take(1000));
                        Clipboard.SetText(errorSummary);

                        // Hiển thị chi tiết lỗi nếu có
                        if (MessageBox.Show($"Có {errors.Count} dòng bị lỗi/bỏ qua.\n\nDanh sách đã copy vào Clipboard.\nBạn có muốn xem chi tiết không?",
                            "Chi tiết lỗi", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            var errorForm = new Form
                            {
                                Text = "Chi tiết lỗi Import",
                                Size = new Size(800, 600),
                                StartPosition = FormStartPosition.CenterParent
                            };
                            var txtErrors = new TextBox
                            {
                                Multiline = true,
                                ScrollBars = ScrollBars.Both,
                                Dock = DockStyle.Fill,
                                Text = errorSummary,
                                ReadOnly = true,
                                Font = new Font("Consolas", 9F)
                            };
                            errorForm.Controls.Add(txtErrors);
                            errorForm.ShowDialog();
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Lỗi import: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ===== DB PAGINATION + FILTER (GLOBAL) =====

        private void RefreshAndGoFirstPage()
        {
            Cursor.Current = Cursors.WaitCursor;
            _pageIndex = 1;
            CountTotalRows();
            LoadPage();
            displayPaginationText(_pageIndex.ToString(), TotalPages.ToString(), _pageSize.ToString(), _totalRows.ToString());
            Cursor.Current = Cursors.Default;
        }

        private string BuildWhereSql(out List<SqlParameter> ps)
        {
            var where = new List<string>();
            ps = new List<SqlParameter>();

            // NgayThongQuan là DATE -> BETWEEN lấy trọn ngày
            if (_filterFrom.HasValue && _filterTo.HasValue)
            {
                var from = _filterFrom.Value.Date;
                var to = _filterTo.Value.Date;
                if (from > to) { var tmp = from; from = to; to = tmp; }

                where.Add("NgayThongQuan BETWEEN @from AND @to");
                ps.Add(new SqlParameter("@from", SqlDbType.Date) { Value = from });
                ps.Add(new SqlParameter("@to", SqlDbType.Date) { Value = to });
            }
            else if (_filterFrom.HasValue)
            {
                where.Add("NgayThongQuan >= @from");
                ps.Add(new SqlParameter("@from", SqlDbType.Date) { Value = _filterFrom.Value.Date });
            }
            else if (_filterTo.HasValue)
            {
                where.Add("NgayThongQuan <= @to");
                ps.Add(new SqlParameter("@to", SqlDbType.Date) { Value = _filterTo.Value.Date });
            }

            if (!string.IsNullOrWhiteSpace(_phanLuong))
            {
                where.Add("PhanLuong = @pl");
                ps.Add(new SqlParameter("@pl", SqlDbType.NVarChar, 50) { Value = _phanLuong });
            }

            if (!string.IsNullOrWhiteSpace(_keyword))
            {
                where.Add("(SoToKhai LIKE @k OR MAWB LIKE @k OR HAWB LIKE @k)");
                ps.Add(new SqlParameter("@k", SqlDbType.NVarChar, 200) { Value = "%" + _keyword + "%" });
            }

            return where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";
        }

        private void CountTotalRows()
        {
            var where = BuildWhereSql(out var ps);
            var sql = $@"
SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;
SELECT COUNT(1)
FROM dbo.MIC29_Import WITH (NOLOCK)
{where};";

            _totalRows = Convert.ToInt64(
                ECUS.Library.Data.ExecuteScalar(sql, CommandType.Text, ps.ToArray())
            );
        }

        private void LoadPage()
        {
            try
            {
                int offset = (_pageIndex - 1) * _pageSize;

                var where = BuildWhereSql(out var ps);
                var sql = $@"
                SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;
                SELECT *, fi.Path as filePath, fi.FileName as fileName
                FROM dbo.MIC29_Import WITH (NOLOCK)
                JOIN dbo.FileImport AS fi ON MIC29_Import.FileId = fi.id
                {where}
                ORDER BY STT
                OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY;";

                ps.Add(new SqlParameter("@offset", SqlDbType.Int) { Value = offset });
                ps.Add(new SqlParameter("@take", SqlDbType.Int) { Value = _pageSize });

                var dt = ECUS.Library.Data.ExecuteDataTable(sql, 120, CommandType.Text, ps.ToArray());

                dataGridView1.AutoGenerateColumns = false;
                _bs.DataSource = dt; // bind qua BindingSource
                UpdatePagerButtons();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không load được trang: " + ex.Message);
            }
        }

        // ===== UI WIRING =====

        private void LoadComboBox()
        {
            var data = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("1",  "Tuần này"),
                new KeyValuePair<string, string>("10", "Tuần trước"),
                new KeyValuePair<string, string>("2",  "Tháng này"),
                new KeyValuePair<string, string>("3",  "Tháng trước"),
                new KeyValuePair<string, string>("4",  "Quý này"),
                new KeyValuePair<string, string>("5",  "Quý trước"),
                new KeyValuePair<string, string>("6",  "Năm này"),
                new KeyValuePair<string, string>("7",  "Năm trước"),
                new KeyValuePair<string, string>("8",  "Tùy chọn"),
                new KeyValuePair<string, string>("9",  "Tất cả"),
            };
            thoiGianComboBox.DataSource = data;
            thoiGianComboBox.DisplayMember = "Value";
            thoiGianComboBox.ValueMember = "Key";
        }

        private void LoadDV()
        {
            dataGridView1.AutoGenerateColumns = false;

            // Gợi ý: set format hiển thị cho DatePicker (không ảnh hưởng giá trị đưa vào SQL)
            try
            {
                dtpFrom.Format = DateTimePickerFormat.Custom;
                dtpFrom.CustomFormat = "dd/MM/yyyy";
                dtpTo.Format = DateTimePickerFormat.Custom;
                dtpTo.CustomFormat = "dd/MM/yyyy";
            }
            catch { }
        }

        private void UpdatePagerButtons()
        {
            if (btnFirst != null) btnFirst.Enabled = (_pageIndex > 1);
            if (btnPrev != null) btnPrev.Enabled = (_pageIndex > 1);
            if (btnNext != null) btnNext.Enabled = (_pageIndex < TotalPages);
            if (btnLast != null) btnLast.Enabled = (_pageIndex < TotalPages);
        }

        private void CBPageSize_Load()
        {
            var pageSizes = new List<int> { 10, 20, 50, 100, 200 };
            cmbPageSize.SelectedIndexChanged -= cmbPageSize_SelectedIndexChanged;
            cmbPageSize.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbPageSize.DataSource = pageSizes;

            if (pageSizes.Contains(_pageSize))
                cmbPageSize.SelectedItem = _pageSize;
            else
            {
                cmbPageSize.SelectedIndex = 0;
                _pageSize = (int)cmbPageSize.SelectedItem;
            }
            cmbPageSize.SelectedIndexChanged += cmbPageSize_SelectedIndexChanged;

            System.Diagnostics.Debug.WriteLine($"[CBPageSize_Load] _pageSize={_pageSize}, selected={cmbPageSize.SelectedItem}");
        }

        private void cmbPageSize_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbPageSize.SelectedItem != null)
            {
                _pageSize = Convert.ToInt32(cmbPageSize.SelectedItem);
                txtPageSize.Text = _pageSize.ToString();
                RefreshAndGoFirstPage();
            }
        }

        private void btnReload_Click(object sender, EventArgs e)
        {
            LoadPage();
        }

        private void button7_Click(object sender, EventArgs e)
        {
            timKiemMoRongTabControl.SelectedIndex = 1;
        }

        // Build SELECT list từ các cột đang hiển thị trên DataGridView
        // - DataPropertyName là tên cột DB
        // - HeaderText là tên cột xuất ra Excel
        // - Có xử lý đặc biệt cho các cột lấy từ bảng FileImport (filePath, fileName)
        private string BuildSelectColumnsForExport(IList<DataGridViewColumn> cols)
        {
            // alias: m = MIC29_Import, fi = FileImport
            var sb = new StringBuilder();
            for (int i = 0; i < cols.Count; i++)
            {
                var c = cols[i];
                if (string.IsNullOrWhiteSpace(c.DataPropertyName)) continue;

                string dp = c.DataPropertyName.Trim();
                string header = (c.HeaderText ?? dp).Replace("]", "]]"); // escape ]

                // map một số field hiển thị lấy từ bảng FileImport
                string expr;
                if (dp.Equals("filePath", StringComparison.OrdinalIgnoreCase))
                    expr = "fi.[Path]";
                else if (dp.Equals("fileName", StringComparison.OrdinalIgnoreCase))
                    expr = "fi.[FileName]";
                else
                    expr = $"m.[{dp}]"; // default lấy từ MIC29_Import

                if (sb.Length > 0) sb.Append(", ");
                sb.Append($"{expr} AS [{header}]");
            }
            // fallback: nếu vì lý do gì không có cột nào, tránh SELECT rỗng
            if (sb.Length == 0) sb.Append("m.*");
            return sb.ToString();
        }


        public void ExportExcel()
        {
            using (var sfd = new SaveFileDialog()
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = "Export_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".xlsx"
            })
            {
                if (sfd.ShowDialog() != DialogResult.OK) return;

                try
                {
                    // 1) Lấy danh sách cột đang hiển thị (để map header và chọn đúng cột DB)
                    var cols = dataGridView1.Columns
                                .Cast<DataGridViewColumn>()
                                .Where(c => c.Visible)
                                .OrderBy(c => c.DisplayIndex)
                                .ToList();

                    if (cols.Count == 0)
                    {
                        MessageBox.Show("Không có cột hiển thị nào để xuất.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    // 2) Dựng WHERE + tham số từ các filter hiện có (dùng lại logic đang phân trang)
                    var where = BuildWhereSql(out var ps);

                    // 3) Dựng SELECT list theo cột hiển thị (alias header)
                    var selectList = BuildSelectColumnsForExport(cols);

                    // 4) Query FULL dữ liệu từ DB (không phân trang), giữ nguyên JOIN như khi load grid
                    var sql = $@"
                    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;
                    SELECT {selectList}
                    FROM dbo.MIC29_Import AS m WITH (NOLOCK)
                    JOIN dbo.FileImport AS fi ON m.FileId = fi.Id
                    {where}
                    ORDER BY m.STT;";

                    var dt = ECUS.Library.Data.ExecuteDataTable(sql, 0, CommandType.Text, ps.ToArray());

                    if (dt == null || dt.Rows.Count == 0)
                    {
                        MessageBox.Show("Không có dữ liệu phù hợp điều kiện lọc để xuất.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    // 5) Xuất Excel (ClosedXML)
                    using (var wb = new XLWorkbook())
                    {
                        var ws = wb.Worksheets.Add(dt, "Data");
                        var tbl = ws.Tables.FirstOrDefault();
                        if (tbl != null)
                        {
                            tbl.ShowAutoFilter = true;
                            tbl.Theme = XLTableTheme.TableStyleLight9;
                        }
                        else
                        {
                            ws.RangeUsed()?.SetAutoFilter();
                        }

                        ws.SheetView.FreezeRows(1);
                        ws.Columns().AdjustToContents();
                        wb.SaveAs(sfd.FileName);
                    }

                    MessageBox.Show("Xuất Excel thành công: " + Path.GetFileName(sfd.FileName),
                        "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Lỗi xuất Excel: " + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }


        // ===== Import Async (1 file) =====
        public async Task ImportExcelAsync()
        {
            string path;
            using (var ofd = new OpenFileDialog
            {
                Filter = "Excel (*.xlsx)|*.xlsx",
                Title = "Chọn file Excel MIC29"
            })
            {
                if (ofd.ShowDialog() != DialogResult.OK) return;
                path = ofd.FileName;
            }
            var fileName = Path.GetFileName(path);
            int fileId = InsertFileImportAndGetId(fileName, path);
            var result = await Task.Run(() => ImportExcelCore(path, fileId));

            RefreshAndGoFirstPage();
            MessageBox.Show($"Import xong: {result.Imported} dòng.\nBỏ qua {result.ErrorCount} dòng lỗi.",
                "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);

            if (result.ErrorCount > 0)
                Clipboard.SetText(string.Join(Environment.NewLine, result.Errors.Take(1000)));
        }

        private sealed class ImportResult
        {
            public int Skipped { get; set; }  // ← Thêm property này
            public int Imported { get; set; }
            public int ErrorCount => Errors?.Count ?? 0;
            public List<string> Errors { get; set; } = new List<string>();
        }

        // Core import dùng khi import folder hoặc async single
        private ImportResult ImportExcelCore(string path, int fileId)
        {
            var result = new ImportResult();
            var staging = CreateSchemaForBulk();

            if (!staging.Columns.Contains("FileId"))
                staging.Columns.Add("FileId", typeof(int));
            if (!staging.Columns.Contains("NgayThongQuan"))
                staging.Columns.Add("NgayThongQuan", typeof(DateTime));

            var importAt = DateTime.Now;

            Func<string, string> Clean = s =>
            {
                if (string.IsNullOrEmpty(s)) return s;
                var filtered = new string(s.Where(ch => !char.IsControl(ch) || ch == '\r' || ch == '\n' || ch == '\t').ToArray());
                return filtered.Trim();
            };

            var headerMapRaw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "N_MAWB (20)", "MAWB" },
        { "N_HAWB (20)", "HAWB" },
        { "Mã loại hình", "MaLoaiHinh" },
        { "Mã phân loại hàng hóa (1)", "MaPhanLoaiHH" },
        { "Mã hiệu phương thức vận chuyển (1)", "MaPhuongThucVC" },
        { "Mã người nhập khẩu (13)", "MaNguoiNK" },
        { "Tên người nhập khẩu (100)", "TenNguoiNK" },
        { "Địa chỉ người nhập khẩu (100)", "DiaChiNguoiNK" },
        { "SDT_NHAP (20)", "SdtNguoiNK" },
        { "Mã bưu chính (7)", "MaBuuChinh" },
        { "DIACHI_XUAT", "DiaChiXuat" },
        { "Mã Nước_XX", "MaNuocXX" },
        { "Số lượng (6)", "SoLuong6" },
        { "Mã đơn vị tính (4)", "MaDVT4" },
        { "Tổng trọng lượng hàng (Gross) (8)", "TongTLGross8" },
        { "Mã đơn vị tính trọng lượng (Gross) (3)", "MaDVTTLGross3" },
        { "Mã địa điểm lưu kho hàng chờ thông quan dự kiến", "MaDiaDiemLuuKho" },
        { "Mã phương tiện vận chuyển", "MaPhuongTienVC" },
        { "Tên tầu (máy bay) chở hàng", "TenPhuongTien" },
        { "Ngày hàng đến", "NgayHangDen" },
        { "Mã địa điểm dỡ hàng (6)", "MaDiaDiemDoHang" },
        { "Trị giá đơn hàng (20)", "TriGiaDonHang" },
        { "Mã đồng tiền của đơn hàng(3)", "TienTeDonHang" },
        { "Trị giá khai báo hải quan (20)", "TriGiaHQ" },
        { "Mã đồng tiền của trị giá hải quan(3)", "TienTeHQ" },
        { "Người nộp thuế", "NguoiNopThue" },
        { "Mã xác định thời hạn nộp thuế", "MaThoiHanNopThue" },
        { "Mã ngân hàng bảo lãnh", "MaNganHangBL" },
        { "Năm phát hành bảo lãnh", "NamPHBaoLanh" },
        { "Kí hiệu chứng từ bảo lãnh", "KyHieuCTBaoLanh" },
        { "Số chứng từ bảo lãnh", "SoCTBaoLanh" },
        { "Phần ghi chú", "GhiChu" },
        { "Số thứ tự dòng hàng hóa (2)", "STTDongHH" },
        { "Mã số hàng hóa", "MaSoHH" },
        { "Thuế suất", "ThueSuat" },
        { "Mô tả hàng hóa (200)", "MoTaHH" },
        { "Mã nước xuất xứ", "MaNuocXXu" },
        { "Mã biểu thuế nhập khẩu", "MaBieuThueNK" },
        { "Số lượng", "SoLuong" },
        { "Mã đơn vị tính", "MaDVT" },
        { "Số tiền thành toán nguyên tệ", "SoTienNT" },
        { "Mã nguyên tệ", "MaNT" },
        { "Đơn giá hóa đơn", "DonGiaHD" },
        { "Mã đồng tiền của đơn giá hóa đơn", "TienTeDonGia" },
        { "Đơn vị của đơn giá hóa đơn và số lượng", "DonViDonGia" },
        { "Trị giá tính thuế", "TriGiaTinhThue" },
        { "Mã miễn thuế nhập khẩu", "MaMienThueNK" },
        { "Mã áp dụng thuế suấ (VAT)", "MaThueVAT" },
        { "Mã miễn / Giảm / Không chịu thuế (VAT)", "MaMienVAT" },
        { "Số tiền giảm thuế và thu khác (VAT)", "TienGiamVAT" },
        { "Mã áp dụng thuế suấ (Môi trường)", "MaThueMT" },
        { "Mã miễn / Giảm / Không chịu thuế Môi trường", "MaMienMT" },
        { "Số tiền giảm thuế và thu khác Môi trường", "TienGiamMT" },
        { "Mã áp dụng thuế suấ (tự vệ)", "MaThueTV" },
        { "Mã miễn / Giảm / Không chịu thuế  (tự vệ)", "MaMienTV" },
        { "Số tiền giảm thuế và thu khác  (tự vệ)", "TienGiamTV" },
        { "Mã áp dụng thuế suất (TTDB)", "MaThueTTDB" },
        { "Mã miễn / Giảm / Không chịu thuế (TTDB)", "MaMienTTDB" },
        { "Số tiền giảm thuế và thu khác(TTDB)", "TienGiamTTDB" },
        { "Mã áp dụng thuế suất (chống bán phá giá)", "MaThueCBPG" },
        { "Mã miễn / Giảm / Không chịu thuế chống bán phá giá", "MaMienCBPG" },
        { "Số tiền giảm thuế và thu khác chống bán phá giá", "TienGiamCBPG" },
        { "Mã Đại Lý", "MaDaiLy" },
        { "CANHAN_TOCHUC(1)", "LoaiChuThe" },
        { "Số tờ khai", "SoToKhai" },
        { "Ngày đăng kí", "NgayDangKi" },
        { "Trạng Thái", "TrangThai" },
        { "Phân luồng", "PhanLuong" },
        { "Ngày thông quan", "NgayThongQuan" },
        { "Mã hải quan", "MaHaiQuan" }
    };

            Func<string, string> Normalize = s =>
            {
                if (s == null) return "";
                s = s.Trim();
                s = Regex.Replace(s, @"\s+", " ");
                s = s.Replace(" (", " (").Replace(") ", ")");
                return s;
            };
            var headerMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in headerMapRaw) headerMap[Normalize(kv.Key)] = kv.Value;

            using (var wb = new ClosedXML.Excel.XLWorkbook(path))
            {
                var ws = wb.Worksheets.FirstOrDefault(x =>
                              string.Equals(x.Name, "MIC29", StringComparison.OrdinalIgnoreCase))
                         ?? wb.Worksheets.Worksheet(1);

                int searchTop = Math.Min(10, ws.LastRowUsed().RowNumber());
                int bestHeaderRow = 0, bestScore = -1, bestLastCol = 0;
                
                for (int r = 1; r <= searchTop; r++)
                {
                    var row = ws.Row(r);
                    if (row == null) continue;

                    int lastCol = ws.LastColumnUsed().ColumnNumber();
                    int score = 0;
                    for (int c = 1; c <= lastCol; c++)
                    {
                        var hdr = Normalize(row.Cell(c).GetString());
                        if (!string.IsNullOrEmpty(hdr) && headerMap.ContainsKey(hdr)) score++;
                    }
                    if (score > bestScore)
                    {
                        bestScore = score; bestHeaderRow = r; bestLastCol = lastCol;
                    }
                }
                if (bestHeaderRow == 0 || bestScore <= 0)
                    throw new InvalidOperationException("Không xác định được dòng header hợp lệ.");

                var headerRow = ws.Row(bestHeaderRow);
                int colCount = bestLastCol;

                var colMap = new Dictionary<int, string>();
                for (int c = 1; c <= colCount; c++)
                {
                    string h = Normalize(headerRow.Cell(c).GetString());
                    if (string.IsNullOrEmpty(h)) continue;
                    if (headerMap.TryGetValue(h, out string dest) && staging.Columns.Contains(dest))
                        colMap[c] = dest;
                }

                var dateCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "NgayHangDen", "NgayDangKi", "NgayThongQuan"
        };

                int startRow = bestHeaderRow + 1;
                int lastRow = ws.RangeUsed().RangeAddress.LastAddress.RowNumber;
                int sttAuto = 1;

                for (int r = startRow; r <= lastRow; r++)
                {
                    try
                    {
                        var row = ws.Row(r);
                        var dr = staging.NewRow();
                        dr["NgayTao"] = importAt;
                        dr["STT"] = sttAuto;
                        dr["FileId"] = fileId;

                        // ===== VALIDATION: Đọc HAWB và MAWB trước =====
                        string hawbValue = null;
                        string mawbValue = null;

                        foreach (var kv in colMap)
                        {
                            int excelCol = kv.Key;
                            string dest = kv.Value;

                            if (dest == "HAWB")
                            {
                                hawbValue = Clean(row.Cell(excelCol).GetString());
                            }
                            else if (dest == "MAWB")
                            {
                                mawbValue = Clean(row.Cell(excelCol).GetString());
                            }
                        }

                        // Kiểm tra HAWB và MAWB: bỏ qua nếu rỗng hoặc chỉ có 1 ký tự
                        bool hawbInvalid = string.IsNullOrWhiteSpace(hawbValue) || hawbValue.Length <= 1;
                        bool mawbInvalid = string.IsNullOrWhiteSpace(mawbValue) || mawbValue.Length <= 1;

                        if (hawbInvalid || mawbInvalid)
                        {
                            // Cả 2 đều không hợp lệ -> bỏ qua hàng này
                            result.Skipped++;
                            result.Errors.Add($"Dòng {r}: Bỏ qua do HAWB và MAWB rỗng hoặc <= 1 ký tự");
                            continue;
                        }

                        // ===== Đọc các cột còn lại =====
                        foreach (var kv in colMap)
                        {
                            int excelCol = kv.Key;
                            string dest = kv.Value;
                            if (dest == "STT") continue;

                            var cell = row.Cell(excelCol);

                            if (dateCols.Contains(dest))
                            {
                                if (TryParseExcelDate_DMY(cell, out DateTime d))
                                    dr[dest] = d;
                                else
                                    dr[dest] = DBNull.Value;
                            }
                            else
                            {
                                var s = Clean(cell.GetString());
                                dr[dest] = string.IsNullOrEmpty(s) ? (object)DBNull.Value : s;
                            }
                        }

                        staging.Rows.Add(dr);
                        sttAuto++;
                        result.Imported++;
                    }
                    catch (Exception exRow)
                    {
                        result.Errors.Add($"Dòng {r}: {exRow.Message}");
                    }
                }
            }

            ECUS.Library.Data.ExecuteInTransaction((cn, tx) =>
            {
                var destCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var cmd = new SqlCommand("SELECT TOP 0 * FROM dbo.MIC29_Import", cn, tx))
                using (var rdr = cmd.ExecuteReader(CommandBehavior.SchemaOnly))
                {
                    var schema = rdr.GetSchemaTable();
                    foreach (DataRow row in schema.Rows)
                        destCols.Add(row["ColumnName"].ToString());
                }

                using (var bulk = new SqlBulkCopy(cn, SqlBulkCopyOptions.Default, tx))
                {
                    bulk.DestinationTableName = "dbo.MIC29_Import";
                    bulk.BatchSize = 5000;
                    bulk.BulkCopyTimeout = 0;

                    foreach (DataColumn c in staging.Columns)
                        if (destCols.Contains(c.ColumnName))
                            bulk.ColumnMappings.Add(c.ColumnName, c.ColumnName);

                    bulk.WriteToServer(staging);
                }
            });

            return result;
        }

        

        public void exportBtn_Click_1(object sender, EventArgs e)
        {
            ExportExcel();
        }

        private void thoiGianComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (thoiGianComboBox.SelectedValue == null) return;

            string key = thoiGianComboBox.SelectedValue.ToString();
            _periodKey = key;

            var (from, to) = GetDateRange(key);
            _filterFrom = from;
            _filterTo = to;

            // đồng bộ UI
            if (from.HasValue) dtpFrom.Value = from.Value;
            if (to.HasValue) dtpTo.Value = to.Value;

            RefreshAndGoFirstPage();
        }

        private (DateTime? from, DateTime? to) GetDateRange(string key)
        {
            var today = DateTime.Today;

            switch (key)
            {
                case "1": // Tuần này (Mon-Sun)
                    {
                        int diff = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
                        var startOfWeek = today.AddDays(-diff);
                        return (startOfWeek, today);
                    }
                case "10": // Tuần trước
                    {
                        int diff = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
                        var startThisWeek = today.AddDays(-diff);
                        var startPrevWeek = startThisWeek.AddDays(-7);
                        var endPrevWeek = startThisWeek.AddDays(-1);
                        return (startPrevWeek, endPrevWeek);
                    }
                case "2": // Tháng này
                    {
                        var startOfMonth = new DateTime(today.Year, today.Month, 1);
                        return (startOfMonth, today);
                    }
                case "3": // Tháng trước
                    {
                        var prevMonth = today.AddMonths(-1);
                        var startPrev = new DateTime(prevMonth.Year, prevMonth.Month, 1);
                        var endPrev = startPrev.AddMonths(1).AddDays(-1);
                        return (startPrev, endPrev);
                    }
                case "4": // Quý này
                    {
                        int quarter = (today.Month - 1) / 3 + 1;
                        var startQuarter = new DateTime(today.Year, (quarter - 1) * 3 + 1, 1);
                        return (startQuarter, today);
                    }
                case "5": // Quý trước
                    {
                        int prevQuarter = ((today.Month - 1) / 3);
                        int year = today.Year;
                        if (prevQuarter == 0) { prevQuarter = 4; year--; }
                        var startPrevQ = new DateTime(year, (prevQuarter - 1) * 3 + 1, 1);
                        var endPrevQ = startPrevQ.AddMonths(3).AddDays(-1);
                        return (startPrevQ, endPrevQ);
                    }
                case "6": // Năm này
                    {
                        var startYear = new DateTime(today.Year, 1, 1);
                        return (startYear, today);
                    }
                case "7": // Năm trước
                    {
                        var startPrevYear = new DateTime(today.Year - 1, 1, 1);
                        var endPrevYear = new DateTime(today.Year - 1, 12, 31);
                        return (startPrevYear, endPrevYear);
                    }
                case "9": // Tất cả
                    return (null, null);
                default: // Tùy chọn
                    return (_filterFrom, _filterTo);
            }
        }

        // ====== Date pickers -> DB filter ======
        private void DatePickersChanged(object sender, EventArgs e)
        {
            if (_suppressPickerEvent) return;

            _periodKey = "8"; // Tùy chọn
            var from = dtpFrom.Value.Date;
            var to = dtpTo.Value.Date;

            if (from > to)
            {
                _suppressPickerEvent = true;
                dtpTo.Value = from;
                _suppressPickerEvent = false;
                to = from;
            }

            if (_filterFrom != from || _filterTo != to)
            {
                _filterFrom = from;
                _filterTo = to;
                RefreshAndGoFirstPage();
            }
        }

        // ====== Quick search (SoToKhai/MAWB/HAWB) -> DB filter ======
        private void btnSearch_Click(object sender, EventArgs e)
        {
            ApplyQuickSearch();
        }

        private void txtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ApplyQuickSearch();
            }
        }

        private void ApplyQuickSearch()
        {
            _keyword = txtTimKiem.Text.Trim();
            RefreshAndGoFirstPage();
        }

        // ====== Radio Phân luồng -> DB filter ======
        private void RadioPhanLuongChanged(object sender, EventArgs e)
        {
            if (xanhRdo.Checked) _phanLuong = "Xanh";
            else if (vangRdo.Checked) _phanLuong = "Vàng";
            else if (doRdo.Checked) _phanLuong = "Đỏ";
            else _phanLuong = null;

            RefreshAndGoFirstPage();
        }

        // (giữ cho khớp UI cũ – không dùng RowFilter nữa)
        private void ApplyAllTextFilters()
        {
            Cursor.Current = Cursors.WaitCursor;
            var dv = _bs.List as DataView; if (dv == null) { Cursor.Current = Cursors.Default; return; }
            string Esc(string s)
            {
                if (s == null) return "";
                s = s.Replace("'", "''");
                s = s.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]").Replace("*", "[*]");
                return s;
            }
            var conds = new List<string>();
            foreach (var kv in _tbMap)
            {
                var tb = kv.Key;
                var col = kv.Value;
                var text = tb.Text.Trim();
                if (string.IsNullOrEmpty(text)) continue;
                conds.Add("[" + col + "] LIKE '%" + Esc(text) + "%'");
            }
            dv.RowFilter = string.Join(" AND ", conds);
            Cursor.Current = Cursors.Default;
        }

        private void ListMICFrm_Load(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;

            LoadDV();
            LoadComboBox();
            dataGridView1.DataSource = _bs; // bind 1 lần

            if (Properties.Settings.Default.is_admin)
            {
                btnChonFile.Visible = true;
                btnFolder.Visible = true;
                exportBtn.Visible = true;
                btnReload.Visible = true;
                btnDeleteRow.Visible = true;
            }

            txtPageSize.KeyDown += txtPageSize_KeyDown;
            thoiGianComboBox.SelectedIndexChanged += thoiGianComboBox_SelectedIndexChanged;

            xanhRdo.CheckedChanged += RadioPhanLuongChanged;
            doRdo.CheckedChanged += RadioPhanLuongChanged;
            vangRdo.CheckedChanged += RadioPhanLuongChanged;

            dtpFrom.ValueChanged += DatePickersChanged;
            dtpTo.ValueChanged += DatePickersChanged;

            btnTimKiem.Click += btnSearch_Click;
            txtTimKiem.KeyDown += txtSearch_KeyDown;

            xanhRdo.Checked = false;
            vangRdo.Checked = false;
            doRdo.Checked = false;

            _tbMap[txtSoToKhai] = "SoToKhai";
            _tbMap[txtMaLoaiHinh] = "MaLoaiHinh";
            _tbMap[txtMaHaiQuan] = "MaHaiQuan";
            _tbMap[txtVanTaiDon] = "MAWB";
            _tbMap[txtHoaDon] = "SoHD";
            _tbMap[txtHopDong] = "SoHDong";

            _debounce = new Timer { Interval = 250 };
            _debounce.Tick += (s, ev) => { _debounce.Stop(); ApplyAllTextFilters(); };
            foreach (var tb in _tbMap.Keys)
                tb.TextChanged += (s, ev) => { _debounce.Stop(); _debounce.Start(); };

            _pageIndex = 1;
            CountTotalRows();
            displayPaginationText(_pageIndex.ToString(), TotalPages.ToString(), _pageSize.ToString(), _totalRows.ToString());
            CBPageSize_Load();
            LoadPage();

            Cursor.Current = Cursors.Default;
        }

        private void txtPageSize_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                Cursor.Current = Cursors.WaitCursor;
                e.SuppressKeyPress = true;
                var text = txtPageSize.Text.Trim();
                if (!int.TryParse(text, out var value) || value <= 0)
                {
                    MessageBox.Show("Vui lòng nhập số nguyên dương.", "Lỗi",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    txtPageSize.Focus();
                    txtPageSize.SelectAll();
                    Cursor.Current = Cursors.Default;
                    return;
                }

                _pageSize = value;
                RefreshAndGoFirstPage();
                Cursor.Current = Cursors.Default;
            }
        }

        private void displayPaginationText(string index, string total, string perPage, string totalRecord)
        {
            lbPage.Text = "Trang " + index + "/" + total + " hiển thị " + perPage + "/ " + totalRecord + " dòng";
        }

        // ===== Import Folder =====
        public async Task ImportFolderAsync()
        {
            using (var fbd = new FolderBrowserDialog
            {
                Description = "Chọn thư mục chứa các file Excel (.xlsx) để import"
            })
            {
                if (fbd.ShowDialog() != DialogResult.OK) return;

                var root = fbd.SelectedPath;
                var files = Directory.EnumerateFiles(root, "*.xlsx", SearchOption.AllDirectories)
                                     .Where(p => !Path.GetFileName(p).StartsWith("~$"))
                                     .ToList();

                if (files.Count == 0)
                {
                    MessageBox.Show("Không tìm thấy file .xlsx nào trong thư mục đã chọn.",
                        "Import Folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                int successFiles = 0;
                int failedFiles = 0;
                int totalImportedRows = 0;

                foreach (var path in files)
                {
                    try
                    {
                        var fileName = Path.GetFileName(path);
                        int fileId = InsertFileImportAndGetId(fileName, path);

                        var result = await Task.Run(() => ImportExcelCore(path, fileId));

                        totalImportedRows += result.Imported;

                        if (result.ErrorCount > 0)
                        {
                            failedFiles++;
                            string msg = $"❌ Lỗi khi import file: {fileName}\n" +
                                         $"Tổng dòng lỗi: {result.ErrorCount}\n\n" +
                                         string.Join(Environment.NewLine, result.Errors.Take(10)) +
                                         (result.ErrorCount > 10 ? "\n..." : "");
                            MessageBox.Show(msg, "Import lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        else
                        {
                            successFiles++;
                            MessageBox.Show($"✅ Import thành công file: {fileName}\n" +
                                            $"Số dòng import: {result.Imported}",
                                            "Import thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                    catch (Exception ex)
                    {
                        failedFiles++;
                        MessageBox.Show($"❌ Lỗi khi xử lý file: {Path.GetFileName(path)}\n\n{ex.Message}",
                            "Import lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }

                try { RefreshAndGoFirstPage(); } catch { }

                MessageBox.Show(
                    $"Hoàn tất import thư mục!\n\n" +
                    $"Thư mục: {root}\n" +
                    $"Tổng file: {files.Count}\n" +
                    $"✔ Thành công: {successFiles}\n" +
                    $"❌ Lỗi: {failedFiles}\n" +
                    $"Tổng dòng import: {totalImportedRows:N0}",
                    "Kết quả Import Folder",
                    MessageBoxButtons.OK,
                    failedFiles == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning
                );
            }
        }

        private async void btnImportFolder_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            await ImportFolderAsync();
            Cursor.Current = Cursors.Default;
        }

        private async void btnFolder_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            await ImportFolderAsync();
            Cursor.Current = Cursors.Default;
        }

        private void btnFirst_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            if (_pageIndex == 1) return;
            _pageIndex = 1;
            LoadPage();
            displayPaginationText(_pageIndex.ToString(), TotalPages.ToString(), _pageSize.ToString(), _totalRows.ToString());
            Cursor.Current = Cursors.Default;
        }

        private void btnLast_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            if (_pageIndex == TotalPages) return;
            _pageIndex = TotalPages;
            LoadPage();
            displayPaginationText(_pageIndex.ToString(), TotalPages.ToString(), _pageSize.ToString(), _totalRows.ToString());
            Cursor.Current = Cursors.Default;
        }

        private void btnPrev_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            if (_pageIndex <= 1) return;
            _pageIndex--;
            LoadPage();
            displayPaginationText(_pageIndex.ToString(), TotalPages.ToString(), _pageSize.ToString(), _totalRows.ToString());
            Cursor.Current = Cursors.Default;
        }

        private void btnNext_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            if (_pageIndex >= TotalPages) return;
            _pageIndex++;
            LoadPage();
            displayPaginationText(_pageIndex.ToString(), TotalPages.ToString(), _pageSize.ToString(), _totalRows.ToString());
            Cursor.Current = Cursors.Default;
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void btnChonFile_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            ImportExcel();
            Cursor.Current = Cursors.Default;
        }

        private void btnReload_Click_1(object sender, EventArgs e)
        {
            LoadPage();
        }

        private int DeleteRecordById(int id)
        {
            string sql = "DELETE FROM MIC29_Import WHERE id = @Id";
            return ECUS.Library.Data.ExecuteNonQuery(sql, CommandType.Text,
                ECUS.Library.Data.P("@Id", id, SqlDbType.Int));
        }

        private void btnDeleteRow_Click(object sender, EventArgs e)
        {
            if (dataGridView1.SelectedRows.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn hàng cần xóa!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Lấy danh sách ID
            List<int> selectedIds = GetSelectedIds();

            if (selectedIds.Count == 0)
            {
                MessageBox.Show("Không tìm thấy ID hợp lệ!", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Xác nhận xóa
            string message = selectedIds.Count == 1
                ? $"Bạn có chắc chắn muốn xóa bản ghi ID = {selectedIds[0]}?"
                : $"Bạn có chắc chắn muốn xóa {selectedIds.Count} bản ghi đã chọn?";

            DialogResult result = MessageBox.Show(message, "Xác nhận xóa",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
            {
                try
                {
                    int deletedCount = 0;
                    int failedCount = 0;

                    // Xóa từng record
                    foreach (int id in selectedIds)
                    {
                        try
                        {
                            int affected = DeleteRecordById(id);
                            if (affected > 0)
                                deletedCount++;
                            else
                                failedCount++;
                        }
                        catch (Exception ex)
                        {
                            failedCount++;
                            MessageBox.Show($"Lỗi khi xóa ID {id}: {ex.Message}", "Lỗi",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }

                    // Thông báo kết quả
                    if (failedCount == 0)
                    {
                        MessageBox.Show($"Đã xóa thành công {deletedCount} bản ghi!", "Thành công",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show($"Xóa thành công: {deletedCount}\nThất bại: {failedCount}",
                            "Kết quả", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }

                    // Load lại dữ liệu
                    LoadPage();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi: {ex.Message}", "Lỗi",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private List<int> GetSelectedIds()
        {
            List<int> ids = new List<int>();

            foreach (DataGridViewRow row in dataGridView1.SelectedRows)
            {
                if (!row.IsNewRow && row.Cells["Id"].Value != null)
                {
                    // Giả sử cột ID tên là "Id"
                    if (int.TryParse(row.Cells["Id"].Value.ToString(), out int id))
                    {
                        ids.Add(id);
                    }
                }
            }

            return ids;
        }

        private void dataGridView1_SelectionChanged(object sender, EventArgs e)
        {
            bool hasValidSelection = dataGridView1.SelectedRows.Count > 0;

            if (hasValidSelection)
            {
                // Kiểm tra không có hàng nào là NewRow
                hasValidSelection = !dataGridView1.SelectedRows.Cast<DataGridViewRow>()
                    .Any(row => row.IsNewRow);
            }

            btnDeleteRow.Enabled = hasValidSelection;
        }
    }
}
