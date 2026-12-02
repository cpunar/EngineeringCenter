using ClosedXML.Excel;
using EngineeringCenter.Infrastructure.Services;
using ExcelDataReader;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize(Roles = "Admin")]
    [ApiController]
    [Route("api/[controller]")]
    public class ImportController : ControllerBase
    {
        private const long MaxBytes = 10 * 1024 * 1024;
        private readonly DeviceImporter _importer;

        public ImportController(DeviceImporter importer) { _importer = importer; }

        // Step 1: read the file and report exactly what would happen. Nothing is saved.
        [HttpPost("preview")]
        public Task<IActionResult> Preview(IFormFile file) => Run(file, commit: false);

        // Step 2: the real import (all or nothing). Rows with problems are reported, never silently dropped.
        [HttpPost("excel")]
        public Task<IActionResult> ImportExcel(IFormFile file) => Run(file, commit: true);

        // Rows that were rejected and then corrected on screen: checked (commit=false) or imported (commit=true) with the same rules.
        [HttpPost("rows")]
        public async Task<IActionResult> Rows([FromBody] FixedRowsRequest req)
        {
            if (req?.Rows == null || req.Rows.Count == 0) return BadRequest("لا توجد صفوف.");
            if (req.Rows.Count > DeviceImporter.MaxRows) return BadRequest("عدد الصفوف كبير.");
            var headers = req.Rows.SelectMany(r => r.Cells.Keys).Distinct().ToList();
            var rows = req.Rows.Select(r => new ImportRow
            {
                RowNumber = r.Row,
                Cells = r.Cells.ToDictionary(c => c.Key, c => (object?)(string.IsNullOrWhiteSpace(c.Value) ? null : c.Value.Trim()))
            }).ToList();
            var actor = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return Ok(await _importer.RunAsync(headers, rows, req.Commit, actor, "تصحيح يدوي"));
        }

        public class FixedRow { public int Row { get; set; } public Dictionary<string, string> Cells { get; set; } = new(); }
        public class FixedRowsRequest { public bool Commit { get; set; } public List<FixedRow> Rows { get; set; } = new(); }

        private async Task<IActionResult> Run(IFormFile file, bool commit)
        {
            if (file == null || file.Length == 0) return BadRequest("No file uploaded.");
            if (file.Length > MaxBytes) return BadRequest("الملف أكبر من 10 ميجابايت.");

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            List<string> headers; List<ImportRow> rows; var notes = new List<string>();
            try
            {
                using var stream = file.OpenReadStream();
                using var reader = ExcelReaderFactory.CreateReader(stream);
                var set = reader.AsDataSet(new ExcelDataSetConfiguration
                {
                    ConfigureDataTable = _ => new ExcelDataTableConfiguration { UseHeaderRow = true }
                });
                if (set.Tables.Count == 0) return BadRequest("الملف فارغ.");

                var table = set.Tables.Cast<DataTable>().FirstOrDefault(t => t.Rows.Count > 0) ?? set.Tables[0];
                var others = set.Tables.Cast<DataTable>().Where(t => t != table && t.Rows.Count > 0).Select(t => t.TableName).ToList();
                if (others.Count > 0) notes.Add($"تمت قراءة الورقة \"{table.TableName}\" فقط. الأوراق التي لم تُقرأ: {string.Join("، ", others)}");

                headers = table.Columns.Cast<DataColumn>().Select(c => c.ColumnName.Trim()).ToList();
                rows = new List<ImportRow>();
                for (int i = 0; i < table.Rows.Count; i++)
                {
                    var cells = new Dictionary<string, object?>();
                    foreach (DataColumn c in table.Columns)
                    {
                        var v = table.Rows[i][c];
                        cells[c.ColumnName.Trim()] = v is DBNull ? null : v;
                    }
                    rows.Add(new ImportRow { RowNumber = i + 2, Cells = cells });      // row 1 is the header
                }
            }
            catch (Exception)
            {
                return BadRequest("تعذر قراءة الملف. تأكد أنه ملف إكسل (.xlsx) سليم وغير محمي بكلمة مرور.");
            }

            var actor = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var report = await _importer.RunAsync(headers, rows, commit, actor, file.FileName);
            report.Notes.InsertRange(0, notes);
            return Ok(report);
        }

        // An empty sheet with the exact column names, so people stop guessing the format.
        [HttpGet("template")]
        public IActionResult Template()
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("الأجهزة");
            ws.RightToLeft = true;
            var cols = new[] { "الجهاز", "القسم", "الماركة", "الموديل", "رقم مسلسل", "الحالة الفنية", "الشركة", "تاريخ انتهاء الضمان",
                               "عقد الصيانة", "تاريخ بدء عقد الصيانة", "تاريخ انتهاء عقد الصيانة", "صاحب/ة العهدة", "رقم التواصل", "ملاحظات" };
            var example = new[] { "جهاز تنفس", "العناية المركزة", "Dräger", "Evita 4", "SN12345", "في الخدمة", "شركة الصيانة", "2027-06-30",
                                  "نعم", "2026-01-01", "2026-12-31", "أحمد علي", "01012345678", "" };
            for (int i = 0; i < cols.Length; i++)
            {
                ws.Cell(1, i + 1).Value = cols[i];
                ws.Cell(1, i + 1).Style.Font.Bold = true;
                ws.Cell(2, i + 1).Value = example[i];
            }
            // text format for the columns Excel likes to corrupt (long numbers, phone numbers with a leading zero)
            foreach (var c in new[] { 5, 13 }) ws.Column(c).Style.NumberFormat.Format = "@";
            ws.Columns().AdjustToContents();
            var notes = wb.Worksheets.Add("تعليمات");
            notes.RightToLeft = true;
            var lines = new[]
            {
                "العمود \"الجهاز\" مطلوب، والباقي اختياري.",
                "الحالة الفنية: في الخدمة، عطلان، تحت التقييم، تحت الصيانة، خارج الخدمة.",
                "عقد الصيانة: نعم أو لا.",
                "التواريخ بصيغة 2026-12-31 أو 31/12/2026 (يوم/شهر/سنة).",
                "الرقم المسلسل ورقم التواصل: اجعل العمود \"نص\" حتى لا يغيّره الإكسل.",
                "احذف الصف الثاني (المثال) قبل الرفع."
            };
            for (int i = 0; i < lines.Length; i++) notes.Cell(i + 1, 1).Value = lines[i];
            notes.Column(1).Width = 90;
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "devices-template.xlsx");
        }
    }
}
