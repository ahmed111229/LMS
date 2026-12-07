using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace LMS.Areas.Instructor.Controllers
{
    [Area("Instructor")]
    [Authorize(Roles = "Instructor")]
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public AttendanceController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        private async Task<int> GetInstructorProfileId()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var profile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            return profile?.Id ?? 0;
        }

        public async Task<IActionResult> Index(int? liveSessionId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            if (liveSessionId.HasValue)
            {
                var session = await _db.LiveSessions
                    .Include(s => s.Course)
                    .Include(s => s.Attendances).ThenInclude(a => a.Student)
                    .FirstOrDefaultAsync(s => s.Id == liveSessionId && s.InstructorId == instructorId);

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو لا تملك صلاحية الوصول";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                var enrolledStudents = await _db.Enrollments
                    .Where(e => e.CourseId == session.CourseId && e.Status == EnrollmentStatus.Active)
                    .Include(e => e.Student)
                    .Select(e => e.Student)
                    .ToListAsync();

                var attendanceDict = session.Attendances.ToDictionary(a => a.StudentId);

                ViewBag.Session = session;
                ViewBag.EnrolledStudents = enrolledStudents;
                ViewBag.AttendanceDict = attendanceDict;
                ViewBag.AttendanceStatuses = new List<SelectListItem>
                {
                    new SelectListItem { Value = "2", Text = "حاضر" },
                    new SelectListItem { Value = "3", Text = "متأخر" },
                    new SelectListItem { Value = "1", Text = "غائب" },
                    new SelectListItem { Value = "5", Text = "معذور" }
                };
                ViewBag.PageTitle = $"تسجيل الحضور: {session.Title}";
                return View();
            }

            var courses = await _db.Courses
                .Where(c => c.InstructorId == instructorId)
                .Include(c => c.LiveSessions.Where(s => !s.IsDeleted))
                .OrderBy(c => c.Title)
                .ToListAsync();

            ViewBag.Courses = courses;
            ViewBag.PageTitle = "اختيار جلسة الحضور";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAttendance(int liveSessionId, int studentId, int status, string? notes)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            try
            {
                var session = await _db.LiveSessions
                    .FirstOrDefaultAsync(s => s.Id == liveSessionId && s.InstructorId == instructorId);

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                var enrollment = await _db.Enrollments
                    .FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == session.CourseId && e.Status == EnrollmentStatus.Active);
                if (enrollment == null) return Forbid();

                if (!Enum.IsDefined(typeof(AttendanceStatus), status)) return BadRequest();

                var attendance = await _db.Attendances
                    .FirstOrDefaultAsync(a => a.StudentId == studentId && a.LiveSessionId == liveSessionId);

                if (attendance == null)
                {
                    attendance = new Attendance
                    {
                        LiveSessionId = liveSessionId,
                        StudentId = studentId,
                        EnrollmentId = enrollment?.Id,
                        Status = (AttendanceStatus)status,
                        Notes = notes,
                        IsExcused = status == (int)AttendanceStatus.Excused
                    };
                    _db.Attendances.Add(attendance);
                }
                else
                {
                    attendance.Status = (AttendanceStatus)status;
                    attendance.Notes = notes;
                    attendance.IsExcused = status == (int)AttendanceStatus.Excused;
                    attendance.UpdatedAt = DateTime.UtcNow;
                }

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تسجيل الحضور بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تسجيل الحضور: {ex.Message}";
            }

            return RedirectToAction(nameof(Index), new { liveSessionId });
        }

        public async Task<IActionResult> Report(int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses
                .Include(c => c.LiveSessions)
                .Include(c => c.Enrollments.Where(e => e.Status == EnrollmentStatus.Active)).ThenInclude(e => e.Student)
                .FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == instructorId);

            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction("Index", "Courses", new { area = "Instructor" });
            }

            var sessions = course.LiveSessions.OrderBy(s => s.ScheduledStartTime).ToList();
            var students = course.Enrollments.Select(e => e.Student).ToList();

            var allAttendance = await _db.Attendances
                .Where(a => a.LiveSession.CourseId == courseId)
                .ToListAsync();

            var reportData = students.Select(s => new
            {
                Student = s,
                Records = sessions.Select(ses =>
                {
                    var att = allAttendance.FirstOrDefault(a => a.StudentId == s.Id && a.LiveSessionId == ses.Id);
                    return new { Session = ses, Attendance = att };
                }).ToList(),
                PresentCount = allAttendance.Count(a => a.StudentId == s.Id && a.Status == AttendanceStatus.Present),
                LateCount = allAttendance.Count(a => a.StudentId == s.Id && a.Status == AttendanceStatus.Late),
                AbsentCount = allAttendance.Count(a => a.StudentId == s.Id && a.Status == AttendanceStatus.Absent),
                ExcusedCount = allAttendance.Count(a => a.StudentId == s.Id && a.Status == AttendanceStatus.Excused)
            }).ToList();

            ViewBag.Course = course;
            ViewBag.Sessions = sessions;
            ViewBag.ReportData = reportData;
            ViewBag.PageTitle = $"تقرير الحضور: {course.Title}";
            return View();
        }

        public async Task<IActionResult> ExportReport(int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses
                .Include(c => c.LiveSessions)
                .Include(c => c.Enrollments.Where(e => e.Status == EnrollmentStatus.Active)).ThenInclude(e => e.Student)
                .FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == instructorId);

            if (course == null) return NotFound();

            var sessions = course.LiveSessions.OrderBy(s => s.ScheduledStartTime).ToList();
            var students = course.Enrollments.Select(e => e.Student).ToList();
            var allAttendance = await _db.Attendances
                .Where(a => a.LiveSession.CourseId == courseId)
                .ToListAsync();

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("تقرير الحضور");

            sheet.Cells[1, 1].Value = "الطالب";
            sheet.Cells[1, 2].Value = "البريد الإلكتروني";
            for (int i = 0; i < sessions.Count; i++)
                sheet.Cells[1, i + 3].Value = ExcelSanitizer.Safe(sessions[i].Title);

            var col = sessions.Count + 3;
            sheet.Cells[1, col].Value = "حاضر";
            sheet.Cells[1, col + 1].Value = "متأخر";
            sheet.Cells[1, col + 2].Value = "غائب";
            sheet.Cells[1, col + 3].Value = "معذور";

            using var headerRange = sheet.Cells[1, 1, 1, col + 3];
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
            headerRange.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);

            int row = 2;
            foreach (var student in students)
            {
                sheet.Cells[row, 1].Value = ExcelSanitizer.Safe(student.FullName);
                sheet.Cells[row, 2].Value = ExcelSanitizer.Safe(student.Email);

                for (int i = 0; i < sessions.Count; i++)
                {
                    var att = allAttendance.FirstOrDefault(a => a.StudentId == student.Id && a.LiveSessionId == sessions[i].Id);
                    sheet.Cells[row, i + 3].Value = ExcelSanitizer.Safe(att?.Status switch
                    {
                        AttendanceStatus.Present => "✓",
                        AttendanceStatus.Late => "متأخر",
                        AttendanceStatus.Excused => "معذور",
                        _ => "غائب"
                    });
                }

                sheet.Cells[row, col].Value = allAttendance.Count(a => a.StudentId == student.Id && a.Status == AttendanceStatus.Present);
                sheet.Cells[row, col + 1].Value = allAttendance.Count(a => a.StudentId == student.Id && a.Status == AttendanceStatus.Late);
                sheet.Cells[row, col + 2].Value = allAttendance.Count(a => a.StudentId == student.Id && a.Status == AttendanceStatus.Absent);
                sheet.Cells[row, col + 3].Value = allAttendance.Count(a => a.StudentId == student.Id && a.Status == AttendanceStatus.Excused);
                row++;
            }

            sheet.Cells[sheet.Dimension.Address].AutoFitColumns();

            var stream = new MemoryStream();
            package.SaveAs(stream);
            stream.Position = 0;

            return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Attendance_{course.Title}_{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }
    }
}
