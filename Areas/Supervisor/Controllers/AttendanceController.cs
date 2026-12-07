using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Supervisor.Controllers
{
    [Area("Supervisor")]
    [Authorize(Roles = "CourseSupervisor")]
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public AttendanceController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        private async Task<int> GetSupervisorProfileId()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var profile = await _db.SupervisorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            return profile?.Id ?? 0;
        }

        private IQueryable<int> GetAssignedCourseIdsQuery(int supervisorId)
        {
            return _db.CourseSupervisors
                .Where(cs => cs.SupervisorId == supervisorId)
                .Select(cs => cs.CourseId);
        }

        public async Task<IActionResult> Index(int? liveSessionId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);

            if (liveSessionId.HasValue)
            {
                var session = await _db.LiveSessions
                    .Include(s => s.Course)
                    .Include(s => s.Attendances).ThenInclude(a => a.Student)
                    .FirstOrDefaultAsync(s => s.Id == liveSessionId && courseIdsQuery.Contains(s.CourseId));

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة";
                    return RedirectToAction("Index", "Dashboard");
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
                .Where(c => courseIdsQuery.Contains(c.Id))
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
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            try
            {
                var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);
                var session = await _db.LiveSessions
                    .FirstOrDefaultAsync(s => s.Id == liveSessionId && !s.IsDeleted && courseIdsQuery.Contains(s.CourseId));

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard");
                }

                var isEnrolled = await _db.Enrollments
                    .AnyAsync(e => e.StudentId == studentId && e.CourseId == session.CourseId &&
                                   e.Status == EnrollmentStatus.Active && !e.IsDeleted);
                if (!isEnrolled) return Forbid();

                if (!Enum.IsDefined(typeof(AttendanceStatus), status)) return BadRequest();

                var attendance = await _db.Attendances
                    .FirstOrDefaultAsync(a => a.StudentId == studentId && a.LiveSessionId == liveSessionId);

                if (attendance == null)
                {
                    attendance = new Attendance
                    {
                        LiveSessionId = liveSessionId,
                        StudentId = studentId,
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
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(Index), new { liveSessionId });
        }
    }
}
