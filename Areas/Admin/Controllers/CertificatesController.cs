using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using ClosedXML.Excel;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class CertificatesController : Controller
    {
        private readonly ApplicationDbContext _db;

        public CertificatesController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(string? search, DateTime? dateFrom, DateTime? dateTo, int? status)
        {
            try
            {
                var query = _db.Certificates
                    .Include(c => c.Student)
                    .Include(c => c.Course)
                    .Where(c => !c.IsDeleted);

                if (!string.IsNullOrWhiteSpace(search))
                    query = query.Where(c => c.CertificateNumber.Contains(search) ||
                                             c.Student.FirstName.Contains(search) ||
                                             c.Student.LastName.Contains(search) ||
                                             c.Course.Title.Contains(search));

                if (dateFrom.HasValue)
                    query = query.Where(c => c.IssuedAt >= dateFrom.Value);

                if (dateTo.HasValue)
                    query = query.Where(c => c.IssuedAt <= dateTo.Value.AddDays(1));

                if (status.HasValue)
                    query = query.Where(c => (int)c.Status == status.Value);

                var certificates = await query
                    .OrderByDescending(c => c.IssuedAt)
                    .ToListAsync();

                return View(certificates);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل الشهادات: " + ex.Message;
                return View(new List<Certificate>());
            }
        }

        public async Task<IActionResult> Details(int id)
        {
            try
            {
                var certificate = await _db.Certificates
                    .Include(c => c.Student)
                    .Include(c => c.Course)
                    .Include(c => c.Enrollment)
                    .Include(c => c.IssuedBy)
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

                if (certificate == null)
                {
                    TempData["Error"] = "الشهادة غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                return View(certificate);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpGet]
        public async Task<IActionResult> Issue(int? enrollmentId)
        {
            try
            {
                if (enrollmentId.HasValue)
                {
                    var enrollment = await _db.Enrollments
                        .Include(e => e.Student)
                        .Include(e => e.Course)
                        .FirstOrDefaultAsync(e => e.Id == enrollmentId.Value);

                    if (enrollment != null)
                    {
                        TempData["Info"] = "تم العثور على التسجيل. استخدم زر إصدار الشهادة لإتمام العملية";
                        return RedirectToAction("Details", new { id = enrollment.Id });
                    }
                }

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Issue(int enrollmentId, Certificate model)
        {
            try
            {
                var enrollment = await _db.Enrollments
                    .Include(e => e.Student)
                    .Include(e => e.Course)
                    .FirstOrDefaultAsync(e => e.Id == enrollmentId && !e.IsDeleted);

                if (enrollment == null)
                {
                    TempData["Error"] = "التسجيل غير موجود";
                    return RedirectToAction(nameof(Issue));
                }

                var admin = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name);

                var certificate = new Certificate
                {
                    CertificateNumber = model.CertificateNumber ?? $"CRT-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}",
                    StudentId = enrollment.StudentId,
                    CourseId = enrollment.CourseId,
                    EnrollmentId = enrollment.Id,
                    VerificationCode = Guid.NewGuid().ToString("N")[..12].ToUpper(),
                    IssuedAt = DateTime.UtcNow,
                    Status = CertificateStatus.Valid,
                    IssuedById = admin?.Id,
                    Notes = model.Notes,
                    CreatedAt = DateTime.UtcNow
                };

                _db.Certificates.Add(certificate);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إصدار الشهادة بنجاح";
                return RedirectToAction(nameof(Details), new { id = certificate.Id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إصدار الشهادة: " + ex.Message;
                return RedirectToAction(nameof(Issue));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Revoke(int id)
        {
            try
            {
                var certificate = await _db.Certificates.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
                if (certificate == null)
                {
                    TempData["Error"] = "الشهادة غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                certificate.Status = CertificateStatus.Revoked;
                certificate.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إلغاء الشهادة بنجاح";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إلغاء الشهادة: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        // Public by design: anyone holding a certificate code can verify it,
        // but only the minimum required data is returned and the endpoint is rate limited.
        [HttpGet]
        [AllowAnonymous]
        [EnableRateLimiting("verify")]
        public async Task<IActionResult> Verify(string? code)
        {
            code = code?.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(code) || code.Length is < 8 or > 64)
            {
                return Json(new { success = false, message = "رمز التحقق غير صالح" });
            }

            var certificate = await _db.Certificates
                .AsNoTracking()
                .Include(c => c.Student)
                .Include(c => c.Course)
                .FirstOrDefaultAsync(c => c.VerificationCode == code && !c.IsDeleted);

            if (certificate == null)
            {
                return Json(new { success = false, message = "لم يتم العثور على شهادة بهذا الرمز" });
            }

            return Json(new
            {
                success = true,
                certificateNumber = certificate.CertificateNumber,
                studentName = certificate.Student.FullName,
                courseTitle = certificate.Course.Title,
                issuedAt = certificate.IssuedAt.ToString("yyyy-MM-dd"),
                status = certificate.Status.ToString()
            });
        }

        public async Task<IActionResult> Export(string? search, DateTime? dateFrom, DateTime? dateTo, int? status)
        {
            try
            {
                var query = _db.Certificates
                    .Include(c => c.Student)
                    .Include(c => c.Course)
                    .Where(c => !c.IsDeleted);

                if (!string.IsNullOrWhiteSpace(search))
                    query = query.Where(c => c.CertificateNumber.Contains(search) ||
                                             c.Student.FirstName.Contains(search) ||
                                             c.Course.Title.Contains(search));

                if (dateFrom.HasValue)
                    query = query.Where(c => c.IssuedAt >= dateFrom.Value);

                if (dateTo.HasValue)
                    query = query.Where(c => c.IssuedAt <= dateTo.Value.AddDays(1));

                if (status.HasValue)
                    query = query.Where(c => (int)c.Status == status.Value);

                var certificates = await query
                    .OrderByDescending(c => c.IssuedAt)
                    .ToListAsync();

                using var workbook = new XLWorkbook();
                var ws = workbook.Worksheets.Add("الشهادات");

                ws.Cell(1, 1).Value = "رقم الشهادة";
                ws.Cell(1, 2).Value = "الطالب";
                ws.Cell(1, 3).Value = "الدورة";
                ws.Cell(1, 4).Value = "تاريخ الإصدار";
                ws.Cell(1, 5).Value = "الحالة";
                ws.Cell(1, 6).Value = "رمز التحقق";

                var headerRow = ws.Row(1);
                headerRow.Style.Font.Bold = true;

                for (int i = 0; i < certificates.Count; i++)
                {
                    var c = certificates[i];
                    var row = i + 2;
                    ws.Cell(row, 1).Value = ExcelSanitizer.Safe(c.CertificateNumber);
                    ws.Cell(row, 2).Value = ExcelSanitizer.Safe(c.Student.FullName);
                    ws.Cell(row, 3).Value = ExcelSanitizer.Safe(c.Course.Title);
                    ws.Cell(row, 4).Value = ExcelSanitizer.Safe(c.IssuedAt.ToString("yyyy-MM-dd"));
                    ws.Cell(row, 5).Value = ExcelSanitizer.Safe(c.Status.ToString());
                    ws.Cell(row, 6).Value = ExcelSanitizer.Safe(c.VerificationCode);
                }

                ws.Columns().AdjustToContents();

                var fileName = $"Certificates_{DateTime.UtcNow:yyyyMMddHHmmss}.xlsx";
                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                stream.Position = 0;

                return File(stream.ToArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تصدير الشهادات: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }
    }
}
