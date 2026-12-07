using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Instructor.Controllers
{
    [Area("Instructor")]
    [Authorize(Roles = "Instructor")]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public DashboardController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

        public async Task<IActionResult> Index()
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0)
            {
                TempData["Error"] = "لم يتم العثور على ملف المدرب";
                return RedirectToAction("Index", "Home", new { area = "" });
            }

            var courseIdsQuery = _db.Courses.Where(c => c.InstructorId == instructorId).Select(c => c.Id);

            ViewBag.TotalCourses = await courseIdsQuery.CountAsync();
            ViewBag.TotalStudents = await _db.Enrollments.CountAsync(e => courseIdsQuery.Contains(e.CourseId) && e.Status == EnrollmentStatus.Active);
            ViewBag.TotalEnrollments = await _db.Enrollments.CountAsync(e => courseIdsQuery.Contains(e.CourseId));
            ViewBag.PendingReviews = await _db.CourseReviews.CountAsync(r => courseIdsQuery.Contains(r.CourseId) && !r.IsApproved);
            ViewBag.TotalRevenue = await _db.Enrollments
                .Where(e => courseIdsQuery.Contains(e.CourseId) && e.Status == EnrollmentStatus.Active)
                .SumAsync(e => (decimal?)e.PaidAmount) ?? 0;
            ViewBag.AverageRating = await _db.CourseReviews
                .Where(r => courseIdsQuery.Contains(r.CourseId) && r.IsApproved)
                .AverageAsync(r => (double?)r.Rating) ?? 0;
            ViewBag.TotalReviews = await _db.CourseReviews.CountAsync(r => courseIdsQuery.Contains(r.CourseId));
            ViewBag.TotalLiveSessions = await _db.LiveSessions.CountAsync(s => s.InstructorId == instructorId);
            ViewBag.UpcomingSessions = await _db.LiveSessions
                .Where(s => s.InstructorId == instructorId && s.ScheduledStartTime > DateTime.UtcNow && s.Status == LiveSessionStatus.Scheduled)
                .OrderBy(s => s.ScheduledStartTime)
                .Take(5)
                .Include(s => s.Course)
                .ToListAsync();
            ViewBag.RecentEnrollments = await _db.Enrollments
                .Where(e => courseIdsQuery.Contains(e.CourseId))
                .OrderByDescending(e => e.CreatedAt)
                .Take(10)
                .Include(e => e.Student)
                .Include(e => e.Course)
                .ToListAsync();
            ViewBag.RecentReviews = await _db.CourseReviews
                .Where(r => courseIdsQuery.Contains(r.CourseId))
                .OrderByDescending(r => r.CreatedAt)
                .Take(10)
                .Include(r => r.Student)
                .Include(r => r.Course)
                .ToListAsync();

            ViewBag.PageTitle = "لوحة تحكم المدرب";
            return View();
        }

        public async Task<IActionResult> MyCourses(string? search, string? status, int page = 1)
        {
            const int pageSize = 12;
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0)
            {
                TempData["Error"] = "لم يتم العثور على ملف المدرب";
                return RedirectToAction("Index", "Home", new { area = "" });
            }

            var query = _db.Courses.Where(c => c.InstructorId == instructorId);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(c => c.Title.Contains(search) || c.Code!.Contains(search));

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CourseStatus>(status, out var courseStatus))
                query = query.Where(c => c.Status == courseStatus);

            var totalCourses = await query.CountAsync();
            var courses = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new
                {
                    c.Id,
                    c.Title,
                    c.Code,
                    c.Price,
                    c.DiscountPrice,
                    c.IsFeatured,
                    c.CreatedAt,
                    c.ThumbnailUrl,
                    Status = c.Status.ToString(),
                    Level = (int)c.Level,
                    CategoryName = c.Category!.Name,
                    ActiveStudents = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                    AverageRating = c.Reviews.Where(r => r.IsApproved).Average(r => (double?)r.Rating) ?? 0,
                    ReviewsCount = c.Reviews.Count,
                    ModulesCount = c.Modules.Count,
                    LessonsCount = c.Modules.SelectMany(m => m.Lessons).Count()
                })
                .ToListAsync();

            ViewBag.Courses = courses;
            ViewBag.Search = search;
            ViewBag.StatusFilter = status;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalCourses / (double)pageSize);
            ViewBag.PageTitle = "دوراتي";
            return View();
        }
    }
}
