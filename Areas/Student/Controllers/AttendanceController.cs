using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Student.Controllers
{
    [Area("Student")]
    [Authorize(Roles = "Student")]
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public AttendanceController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var enrolledCourseIdsQuery = _db.Enrollments
                .Where(e => e.StudentId == userId && e.Status == EnrollmentStatus.Active)
                .Select(e => e.CourseId);

            var sessions = await _db.LiveSessions
                .Where(s => enrolledCourseIdsQuery.Contains(s.CourseId))
                .Include(s => s.Course)
                .Include(s => s.Attendances.Where(a => a.StudentId == userId))
                .OrderByDescending(s => s.ScheduledStartTime)
                .ToListAsync();

            var attendanceSummary = new
            {
                Total = sessions.Count,
                Present = sessions.Count(s => s.Attendances.Any(a => a.Status == AttendanceStatus.Present)),
                Late = sessions.Count(s => s.Attendances.Any(a => a.Status == AttendanceStatus.Late)),
                Absent = sessions.Count(s => !s.Attendances.Any() || s.Attendances.All(a => a.Status == AttendanceStatus.Absent)),
                Excused = sessions.Count(s => s.Attendances.Any(a => a.Status == AttendanceStatus.Excused))
            };

            ViewBag.Sessions = sessions;
            ViewBag.Summary = attendanceSummary;
            ViewBag.PageTitle = "سجل الحضور";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(int liveSessionId)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            try
            {
                var session = await _db.LiveSessions
                    .Include(s => s.Course)
                    .FirstOrDefaultAsync(s => s.Id == liveSessionId && s.Status == LiveSessionStatus.Live);

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير متاحة لتسجيل الحضور حالياً";
                    return RedirectToAction(nameof(Index));
                }

                var enrolled = await _db.Enrollments.AnyAsync(e =>
                    e.StudentId == userId && e.CourseId == session.CourseId && e.Status == EnrollmentStatus.Active);

                if (!enrolled)
                {
                    TempData["Error"] = "يجب أن تكون مسجلاً في الدورة لتسجيل الحضور";
                    return RedirectToAction(nameof(Index));
                }

                var existingAttendance = await _db.Attendances
                    .FirstOrDefaultAsync(a => a.StudentId == userId && a.LiveSessionId == liveSessionId);

                if (existingAttendance != null)
                {
                    TempData["Info"] = "تم تسجيل حضورك مسبقاً في هذه الجلسة";
                    return RedirectToAction(nameof(Index));
                }

                var enrollment = await _db.Enrollments
                    .FirstOrDefaultAsync(e => e.StudentId == userId && e.CourseId == session.CourseId);

                var now = DateTime.UtcNow;
                var scheduledStart = session.ScheduledStartTime;
                var minutesLate = (now - scheduledStart).TotalMinutes;

                var status = minutesLate <= 10 ? AttendanceStatus.Present : AttendanceStatus.Late;

                var attendance = new Attendance
                {
                    LiveSessionId = liveSessionId,
                    StudentId = userId,
                    EnrollmentId = enrollment?.Id,
                    Status = status,
                    CheckInTime = now,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    DeviceInfo = Request.Headers["User-Agent"].ToString()
                };

                _db.Attendances.Add(attendance);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم تسجيل حضورك بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تسجيل الحضور: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
