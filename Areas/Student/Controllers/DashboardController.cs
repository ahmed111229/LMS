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
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public DashboardController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        private int GetUserId() => int.Parse(_userManager.GetUserId(User)!);

        public async Task<IActionResult> Index()
        {
            var userId = GetUserId();

            var enrollments = await _db.Enrollments
                .Where(e => e.StudentId == userId && e.Status != EnrollmentStatus.Cancelled)
                .Include(e => e.Course).ThenInclude(c => c.Instructor).ThenInclude(i => i!.User)
                .Include(e => e.Course).ThenInclude(c => c.LiveSessions)
                .ToListAsync();

            ViewBag.ActiveEnrollments = enrollments.Count(e => e.Status == EnrollmentStatus.Active);
            ViewBag.CompletedEnrollments = enrollments.Count(e => e.Status == EnrollmentStatus.Completed);
            ViewBag.TotalEnrollments = enrollments.Count;
            ViewBag.AverageProgress = enrollments.Any() ? (int)enrollments.Average(e => e.ProgressPercentage) : 0;

            ViewBag.UpcomingLiveSessions = await _db.LiveSessions
                .Where(s => s.Course.Enrollments.Any(e => e.StudentId == userId && e.Status != EnrollmentStatus.Cancelled) && s.ScheduledStartTime > DateTime.UtcNow && s.Status == LiveSessionStatus.Scheduled)
                .OrderBy(s => s.ScheduledStartTime)
                .Take(5)
                .Include(s => s.Course)
                .ToListAsync();

            ViewBag.RecentGrades = await _db.ExamAttempts
                .Where(a => a.StudentId == userId && a.Status == ExamAttemptStatus.Graded)
                .OrderByDescending(a => a.GradedAt)
                .Take(5)
                .Include(a => a.Exam)
                .Include(a => a.Exam).ThenInclude(e => e.Course)
                .ToListAsync();

            ViewBag.RecentCertificates = await _db.Certificates
                .Where(c => c.StudentId == userId)
                .OrderByDescending(c => c.IssuedAt)
                .Take(5)
                .Include(c => c.Course)
                .ToListAsync();

            ViewBag.Enrollments = enrollments.OrderByDescending(e => e.CreatedAt).Take(10).ToList();
            ViewBag.Notifications = await _db.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Take(10)
                .ToListAsync();
            ViewBag.PageTitle = "لوحة تحكم الطالب";
            return View();
        }

        public async Task<IActionResult> MyCourses(string? search, string? status, int page = 1)
        {
            const int pageSize = 12;
            var userId = GetUserId();

            var query = _db.Enrollments
                .Where(e => e.StudentId == userId)
                .Include(e => e.Course).ThenInclude(c => c.Category)
                .Include(e => e.Course).ThenInclude(c => c.Instructor).ThenInclude(i => i!.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(e => e.Course.Title.Contains(search) || e.Course.Code!.Contains(search));

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<EnrollmentStatus>(status, out var enrollmentStatus))
                query = query.Where(e => e.Status == enrollmentStatus);

            var total = await query.CountAsync();
            var enrollments = await query
                .OrderByDescending(e => e.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Enrollments = enrollments;
            ViewBag.Search = search;
            ViewBag.StatusFilter = status;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.PageTitle = "دوراتي المسجلة";
            return View();
        }
    }
}
