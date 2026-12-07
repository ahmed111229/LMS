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
    public class ReviewsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReviewsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

        public async Task<IActionResult> Index(int? courseId, int page = 1)
        {
            const int pageSize = 20;
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            var courseIdsQuery = _db.Courses.Where(c => c.InstructorId == instructorId).Select(c => c.Id);

            var query = _db.CourseReviews
                .Where(r => courseIdsQuery.Contains(r.CourseId))
                .Include(r => r.Course)
                .Include(r => r.Student)
                .AsQueryable();

            if (courseId.HasValue)
                query = query.Where(r => r.CourseId == courseId.Value);

            var total = await query.CountAsync();
            var reviews = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var avgRating = reviews.Any() ? reviews.Average(r => r.Rating) : 0;

            ViewBag.Reviews = reviews;
            ViewBag.Courses = await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync();
            ViewBag.CourseId = courseId;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.TotalReviews = total;
            ViewBag.AverageRating = avgRating;
            ViewBag.PendingApproval = reviews.Count(r => !r.IsApproved);
            ViewBag.PageTitle = "التقييمات";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var instructorId = await GetInstructorProfileId();
            var review = await _db.CourseReviews
                .Include(r => r.Course)
                .FirstOrDefaultAsync(r => r.Id == id && r.Course.InstructorId == instructorId);
            if (review == null)
            {
                TempData["Error"] = "التقييم غير موجود";
                return RedirectToAction(nameof(Index));
            }

            review.IsApproved = true;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم اعتماد التقييم";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var instructorId = await GetInstructorProfileId();
            var review = await _db.CourseReviews
                .Include(r => r.Course)
                .FirstOrDefaultAsync(r => r.Id == id && r.Course.InstructorId == instructorId);
            if (review == null)
            {
                TempData["Error"] = "التقييم غير موجود";
                return RedirectToAction(nameof(Index));
            }

            _db.Remove(review);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم حذف التقييم";
            return RedirectToAction(nameof(Index));
        }
    }
}
