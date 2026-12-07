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
    public class ReviewsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReviewsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var reviews = await _db.Set<CourseReview>()
                .Where(r => r.StudentId == userId)
                .OrderByDescending(r => r.CreatedAt)
                .Include(r => r.Course)
                .ToListAsync();

            var enrolledCourses = await _db.Enrollments
                .Where(e => e.StudentId == userId && e.Status == EnrollmentStatus.Active)
                .Include(e => e.Course)
                .ToListAsync();

            var reviewedCourseIds = reviews.Select(r => r.CourseId).ToHashSet();
            var canReview = enrolledCourses
                .Where(e => !reviewedCourseIds.Contains(e.CourseId))
                .Select(e => e.Course)
                .ToList();

            ViewBag.Reviews = reviews;
            ViewBag.CanReviewCourses = canReview;
            ViewBag.TotalReviews = reviews.Count;
            ViewBag.PageTitle = "التقييمات";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int courseId, int rating, string? comment, bool isAnonymous)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var enrollment = await _db.Enrollments
                .FirstOrDefaultAsync(e => e.StudentId == userId && e.CourseId == courseId && e.Status == EnrollmentStatus.Active);
            if (enrollment == null)
            {
                TempData["Error"] = "يجب أن تكون مسجلاً في الدورة لتقييمها";
                return RedirectToAction(nameof(Index));
            }

            var existing = await _db.Set<CourseReview>()
                .AnyAsync(r => r.StudentId == userId && r.CourseId == courseId);
            if (existing)
            {
                TempData["Warning"] = "لقد قمت بتقييم هذه الدورة بالفعل";
                return RedirectToAction(nameof(Index));
            }

            var review = new CourseReview
            {
                CourseId = courseId,
                StudentId = userId,
                Rating = Math.Clamp(rating, 1, 5),
                Comment = comment,
                IsAnonymous = isAnonymous,
                CreatedAt = DateTime.UtcNow
            };

            _db.Add(review);
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم إضافة التقييم بنجاح";
            return RedirectToAction(nameof(Index));
        }
    }
}
