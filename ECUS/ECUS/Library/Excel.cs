using ClosedXML.Excel;
using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ECUS.Library
{
    public static class Excel
    {
        /// <summary>
        /// Đọc 1 sheet thành DataTable.
        /// sheetName = null -> lấy sheet đầu.
        /// firstRowHasHeader = true -> dùng dòng đầu làm header.
        /// </summary>
        public static DataTable ReadSheetToDataTable(string filePath, string sheetName = null, bool firstRowHasHeader = true)
        {
            using (var wb = new XLWorkbook(filePath))
            {
                var ws = sheetName == null ? wb.Worksheets.Worksheet(1) : wb.Worksheet(sheetName);
                if (ws == null) throw new ArgumentException("Không tìm thấy sheet: " + sheetName);

                var range = ws.RangeUsed();
                var dt = new DataTable(ws.Name);

                if (range == null)
                    return dt;

                var firstRow = range.FirstRowUsed();
                var lastRow = range.LastRowUsed();
                var allRows = ws.Rows(firstRow.RowNumber(), lastRow.RowNumber()).ToList();

                // số cột dựa theo range
                int colCount = range.ColumnCount();

                // Tạo cột
                if (firstRowHasHeader)
                {
                    var headerRow = allRows.First();
                    for (int c = 1; c <= colCount; c++)
                    {
                        var name = headerRow.Cell(c).GetFormattedString();
                        if (string.IsNullOrWhiteSpace(name)) name = "Column" + c;
                        if (dt.Columns.Contains(name)) name = name + "_" + c;
                        dt.Columns.Add(name);
                    }
                }
                else
                {
                    for (int c = 1; c <= colCount; c++)
                        dt.Columns.Add("Column" + c);
                }

                // Dữ liệu
                int startRow = firstRowHasHeader ? 2 : 1;
                for (int r = startRow; r <= allRows.Count; r++)
                {
                    // map row index về worksheet
                    var sourceRow = ws.Row(r + firstRow.RowNumber() - 1);
                    var dr = dt.NewRow();
                    for (int c = 1; c <= colCount; c++)
                    {
                        var cell = sourceRow.Cell(c);
                        // Dùng giá trị đã định dạng (ngày/số theo Excel)
                        dr[c - 1] = cell.GetFormattedString();
                        // Nếu cần raw: dr[c - 1] = cell.Value == null ? "" : cell.Value.ToString();
                    }
                    dt.Rows.Add(dr);
                }

                return dt;
            }
        }

        /// <summary>
        /// Lấy danh sách tên sheet.
        /// </summary>
        public static string[] GetSheetNames(string filePath)
        {
            using (var wb = new XLWorkbook(filePath))
            {
                return wb.Worksheets.Select(w => w.Name).ToArray();
            }
        }

        /// <summary>
        /// Ghi DataTable ra .xlsx (sheetName tùy chọn), có header style + autofit.
        /// </summary>
        public static void WriteDataTable(DataTable table, string savePath, string sheetName = "Sheet1")
        {
            using (var wb = new XLWorkbook())
            {
                var ws = wb.Worksheets.Add(sheetName);

                // InsertTable: đổ DataTable (true = includeHeaders)
                var rngTable = ws.Cell(1, 1).InsertTable(table, true);

                // Style header
                var header = rngTable.Range(1, 1, 1, table.Columns.Count);
                header.Style.Font.Bold = true;
                header.Style.Fill.BackgroundColor = XLColor.LightGray;

                // Autofit
                ws.Columns().AdjustToContents();

                wb.SaveAs(savePath);
            }
        }
    }
}


