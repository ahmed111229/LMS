using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using ClosedXML.Excel;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public ReportsController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var now = DateTime.UtcNow;
                var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

                ViewBag.TotalCourses = await _db.Courses.CountAsync(c => !c.IsDeleted);
                ViewBag.PublishedCourses = await _db.Courses.CountAsync(c => c.Status == CourseStatus.Published && !c.IsDeleted);
                ViewBag.TotalStudents = await _db.StudentProfiles.CountAsync(s => !s.IsDeleted);
                ViewBag.TotalInstructors = await _db.InstructorProfiles.CountAsync(i => !i.IsDeleted);
                ViewBag.TotalEnrollments = await _db.Enrollments.CountAsync(e => !e.IsDeleted);
                ViewBag.MonthlyEnrollments = await _db.Enrollments.CountAsync(e => e.CreatedAt >= monthStart && !e.IsDeleted);
                ViewBag.TotalRevenue = await _db.Payments.Where(p => p.Status == PaymentStatus.Completed).SumAsync(p => p.NetAmount);
                ViewBag.MonthlyRevenue = await _db.Payments.Where(p => p.Status == PaymentStatus.Completed && p.PaidAt >= monthStart).SumAsync(p => p.NetAmount);
                ViewBag.TotalCertificates = await _db.Certificates.CountAsync(c => c.Status == CertificateStatus.Valid && !c.IsDeleted);

                return View();
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل التقرير: " + ex.Message;
                return View();
            }
        }

        public async Task<IActionResult> Revenue(DateTime? from, DateTime? to)
        {
            try
            {
                from ??= DateTime.UtcNow.AddMonths(-1);
                to ??= DateTime.UtcNow;

                var payments = await _db.Payments
                    .Include(p => p.User)
                    .Include(p => p.Enrollment).ThenInclude(e => e!.Course)
                    .Where(p => p.Status == PaymentStatus.Completed && p.PaidAt >= from && p.PaidAt <= to.Value.AddDays(1))
                    .OrderByDescending(p => p.PaidAt)
                    .ToListAsync();

                ViewBag.From = from.Value.ToString("yyyy-MM-dd");
                ViewBag.To = to.Value.ToString("yyyy-MM-dd");
                ViewBag.TotalRevenue = payments.Sum(p => p.NetAmount);
                ViewBag.TotalPayments = payments.Count;

                return View(payments);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل تقرير الإيرادات: " + ex.Message;
                return View(new List<Payment>());
            }
        }

        public async Task<IActionResult> Enrollments(DateTime? from, DateTime? to, int? courseId, int? categoryId)
        {
            try
            {
                var query = _db.Enrollments
                    .Include(e => e.Student)
                    .Include(e => e.Course).ThenInclude(c => c.Category)
                    .Where(e => !e.IsDeleted);

                if (from.HasValue)
                    query = query.Where(e => e.CreatedAt >= from.Value);
                if (to.HasValue)
                    query = query.Where(e => e.CreatedAt <= to.Value.AddDays(1));
                if (courseId.HasValue)
                    query = query.Where(e => e.CourseId == courseId.Value);
                if (categoryId.HasValue)
                    query = query.Where(e => e.Course.CategoryId == categoryId.Value);

                ViewBag.Courses = await _db.Courses.Where(c => !c.IsDeleted).OrderBy(c => c.Title).ToListAsync();
                ViewBag.Categories = await _db.Categories.Where(c => !c.IsDeleted).OrderBy(c => c.Name).ToListAsync();
                ViewBag.From = from?.ToString("yyyy-MM-dd");
                ViewBag.To = to?.ToString("yyyy-MM-dd");
                ViewBag.CourseId = courseId;
                ViewBag.CategoryId = categoryId;

                var enrollments = await query.OrderByDescending(e => e.CreatedAt).ToListAsync();
                return View(enrollments);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل تقرير التسجيلات: " + ex.Message;
                return View(new List<Enrollment>());
            }
        }

        public async Task<IActionResult> Students(DateTime? from, DateTime? to)
        {
            try
            {
                from ??= DateTime.UtcNow.AddMonths(-1);
                to ??= DateTime.UtcNow;

                var students = await _db.StudentProfiles
                    .Include(s => s.User)
                    .Include(s => s.Enrollments)
                    .Where(s => !s.IsDeleted && s.User.IsActive)
                    .OrderByDescending(s => s.Enrollments.Count)
                    .ToListAsync();

                ViewBag.ActiveStudents = students.Count;
                ViewBag.From = from.Value.ToString("yyyy-MM-dd");
                ViewBag.To = to.Value.ToString("yyyy-MM-dd");

                return View(students);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل تقرير الطلاب: " + ex.Message;
                return View(new List<StudentProfile>());
            }
        }

        public async Task<IActionResult> Courses()
        {
            try
            {
                var courses = await _db.Courses
                    .Include(c => c.Category)
                    .Include(c => c.Instructor).ThenInclude(i => i!.User)
                    .Include(c => c.Enrollments)
                    .Include(c => c.Modules).ThenInclude(m => m.Lessons)
                    .Where(c => !c.IsDeleted)
                    .OrderByDescending(c => c.Enrollments.Count)
                    .ToListAsync();

                ViewBag.TotalCourses = courses.Count;
                return View(courses);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل تقرير الأداء: " + ex.Message;
                return View(new List<Course>());
            }
        }

        public async Task<IActionResult> ExportRevenue(DateTime? from, DateTime? to)
        {
            try
            {
                from ??= DateTime.UtcNow.AddMonths(-1);
                to ??= DateTime.UtcNow;

                var payments = await _db.Payments
                    .Include(p => p.User)
                    .Include(p => p.Enrollment).ThenInclude(e => e!.Course)
                    .Where(p => p.Status == PaymentStatus.Completed && p.PaidAt >= from && p.PaidAt <= to.Value.AddDays(1))
                    .OrderByDescending(p => p.PaidAt)
                    .ToListAsync();

                using var workbook = new XLWorkbook();
                var ws = workbook.Worksheets.Add("الإيرادات");

                ws.Cell(1, 1).Value = "رقم الدفع";
                ws.Cell(1, 2).Value = "المستخدم";
                ws.Cell(1, 3).Value = "الدورة";
                ws.Cell(1, 4).Value = "المبلغ";
                ws.Cell(1, 5).Value = "صافي المبلغ";
                ws.Cell(1, 6).Value = "طريقة الدفع";
                ws.Cell(1, 7).Value = "تاريخ الدفع";

                var headerRow = ws.Row(1);
                headerRow.Style.Font.Bold = true;

                for (int i = 0; i < payments.Count; i++)
                {
                    var p = payments[i];
                    var row = i + 2;
                    ws.Cell(row, 1).Value = ExcelSanitizer.Safe(p.PaymentNumber);
                    ws.Cell(row, 2).Value = ExcelSanitizer.Safe(p.User.FullName);
                    ws.Cell(row, 3).Value = ExcelSanitizer.Safe(p.Enrollment?.Course?.Title ?? "-");
                    ws.Cell(row, 4).Value = (double)p.Amount;
                    ws.Cell(row, 5).Value = (double)p.NetAmount;
                    ws.Cell(row, 6).Value = ExcelSanitizer.Safe(p.Method.ToString());
                    ws.Cell(row, 7).Value = ExcelSanitizer.Safe(p.PaidAt?.ToString("yyyy-MM-dd HH:mm"));
                }

                ws.Columns().AdjustToContents();
                var fileName = $"Revenue_{DateTime.UtcNow:yyyyMMddHHmmss}.xlsx";
                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                stream.Position = 0;

                return File(stream.ToArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تصدير التقرير: " + ex.Message;
                return RedirectToAction(nameof(Revenue));
            }
        }

        public async Task<IActionResult> ExportEnrollments(DateTime? from, DateTime? to, int? courseId, int? categoryId)
        {
            try
            {
                var query = _db.Enrollments
                    .Include(e => e.Student)
                    .Include(e => e.Course).ThenInclude(c => c.Category)
                    .Where(e => !e.IsDeleted);

                if (from.HasValue)
                    query = query.Where(e => e.CreatedAt >= from.Value);
                if (to.HasValue)
                    query = query.Where(e => e.CreatedAt <= to.Value.AddDays(1));
                if (courseId.HasValue)
                    query = query.Where(e => e.CourseId == courseId.Value);
                if (categoryId.HasValue)
                    query = query.Where(e => e.Course.CategoryId == categoryId.Value);

                var enrollments = await query.OrderByDescending(e => e.CreatedAt).ToListAsync();

                using var workbook = new XLWorkbook();
                var ws = workbook.Worksheets.Add("التسجيلات");

                ws.Cell(1, 1).Value = "الطالب";
                ws.Cell(1, 2).Value = "الدورة";
                ws.Cell(1, 3).Value = "التصنيف";
                ws.Cell(1, 4).Value = "الحالة";
                ws.Cell(1, 5).Value = "تاريخ التسجيل";
                ws.Cell(1, 6).Value = "المبلغ";
                ws.Cell(1, 7).Value = "التقدم";

                var headerRow = ws.Row(1);
                headerRow.Style.Font.Bold = true;

                for (int i = 0; i < enrollments.Count; i++)
                {
                    var e = enrollments[i];
                    var row = i + 2;
                    ws.Cell(row, 1).Value = ExcelSanitizer.Safe(e.Student.FullName);
                    ws.Cell(row, 2).Value = ExcelSanitizer.Safe(e.Course.Title);
                    ws.Cell(row, 3).Value = ExcelSanitizer.Safe(e.Course.Category?.Name ?? "-");
                    ws.Cell(row, 4).Value = ExcelSanitizer.Safe(e.Status.ToString());
                    ws.Cell(row, 5).Value = ExcelSanitizer.Safe(e.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
                    ws.Cell(row, 6).Value = (double)e.TotalAmount;
                    ws.Cell(row, 7).Value = ExcelSanitizer.Safe($"{e.ProgressPercentage}%");
                }

                ws.Columns().AdjustToContents();
                var fileName = $"Enrollments_{DateTime.UtcNow:yyyyMMddHHmmss}.xlsx";
                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                stream.Position = 0;

                return File(stream.ToArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تصدير التقرير: " + ex.Message;
                return RedirectToAction(nameof(Enrollments));
            }
        }
    }
}
