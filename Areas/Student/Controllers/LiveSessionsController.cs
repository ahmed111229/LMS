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
    public class LiveSessionsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public LiveSessionsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

            var now = DateTime.UtcNow;
            var upcoming = await _db.LiveSessions
                .Where(s => enrolledCourseIdsQuery.Contains(s.CourseId) && s.ScheduledStartTime > now && !s.IsDeleted)
                .OrderBy(s => s.ScheduledStartTime)
                .Include(s => s.Course)
                .ToListAsync();

            var past = await _db.LiveSessions
                .Where(s => enrolledCourseIdsQuery.Contains(s.CourseId) && s.ScheduledStartTime <= now && !s.IsDeleted)
                .OrderByDescending(s => s.ScheduledStartTime)
                .Include(s => s.Course)
                .ToListAsync();

            var liveNow = await _db.LiveSessions
                .Where(s => enrolledCourseIdsQuery.Contains(s.CourseId) && s.Status == LiveSessionStatus.Live && !s.IsDeleted)
                .Include(s => s.Course)
                .ToListAsync();

            ViewBag.Upcoming = upcoming;
            ViewBag.Past = past;
            ViewBag.LiveNow = liveNow;
            ViewBag.PageTitle = "الجلسات المباشرة";
            return View();
        }

        public async Task<IActionResult> Join(int id)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var session = await _db.LiveSessions
                .Include(s => s.Course)
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted);

            if (session == null)
            {
                TempData["Error"] = "الجلسة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            var isEnrolled = await _db.Enrollments
                .AnyAsync(e => e.StudentId == userId && e.CourseId == session.CourseId && e.Status == EnrollmentStatus.Active);
            if (!isEnrolled)
            {
                TempData["Error"] = "ليس لديك صلاحية للدخول لهذه الجلسة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Session = session;
            ViewBag.PageTitle = $"بث مباشر: {session.Title}";
            return View("Room");
        }
    }
}
