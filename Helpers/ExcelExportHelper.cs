using System.Data;
using System.Text;
using ClosedXML.Excel;

namespace LMS.Helpers
{
    public static class ExcelExportHelper
    {
        public static byte[] ExportToExcel<T>(IEnumerable<T> data, string sheetName = "Sheet1", Dictionary<string, Func<T, object>>? columns = null)
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add(sheetName);

            if (columns != null && columns.Count > 0)
            {
                var colIndex = 1;
                foreach (var (header, _) in columns)
                {
                    worksheet.Cell(1, colIndex).Value = header;
                    worksheet.Cell(1, colIndex).Style.Font.Bold = true;
                    colIndex++;
                }

                var rowIndex = 2;
                foreach (var item in data)
                {
                    colIndex = 1;
                    foreach (var (_, selector) in columns)
                    {
                        var value = selector(item);
                        worksheet.Cell(rowIndex, colIndex).Value = GetXLValue(value);
                        colIndex++;
                    }
                    rowIndex++;
                }
            }
            else
            {
                var properties = typeof(T).GetProperties();
                var colIndex = 1;
                foreach (var prop in properties)
                {
                    worksheet.Cell(1, colIndex).Value = prop.Name;
                    worksheet.Cell(1, colIndex).Style.Font.Bold = true;
                    colIndex++;
                }

                var rowIndex = 2;
                foreach (var item in data)
                {
                    colIndex = 1;
                    foreach (var prop in properties)
                    {
                        var value = prop.GetValue(item);
                        worksheet.Cell(rowIndex, colIndex).Value = GetXLValue(value);
                        colIndex++;
                    }
                    rowIndex++;
                }
            }

            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        public static byte[] ExportDataTableToExcel(DataTable dataTable, string sheetName = "Sheet1")
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add(sheetName);

            // Clone so callers' data is not mutated while neutralising formulas.
            var safeTable = dataTable.Copy();
            foreach (DataRow row in safeTable.Rows)
            {
                foreach (DataColumn column in safeTable.Columns)
                {
                    if (column.DataType == typeof(string) && row[column] != DBNull.Value)
                        row[column] = ExcelSanitizer.Safe(row[column]?.ToString());
                }
            }

            worksheet.Cell(1, 1).InsertTable(safeTable);
            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        private static XLCellValue GetXLValue(object? value)
        {
            return value switch
            {
                null => string.Empty,
                string s => ExcelSanitizer.Safe(s),
                int i => i,
                long l => l,
                decimal d => (double)d,
                float f => (double)f,
                double d => d,
                bool b => b,
                DateTime dt => dt,
                _ => value.ToString()
            };
        }
    }
}
