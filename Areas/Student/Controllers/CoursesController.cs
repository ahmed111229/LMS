using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Student.Controllers
{
    [Area("Student")]
    [Authorize(Roles = "Student")]
    public class CoursesController : Controller
    {
        private readonly ApplicationDbContext _db;

        public CoursesController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(string? search, int? categoryId, int? level, int page = 1)
        {
            try
            {
                const int pageSize = 8;

                var query = _db.Courses
                    .Include(c => c.Category)
                    .Include(c => c.Instructor).ThenInclude(i => i!.User)
                    .Where(c => c.Status == CourseStatus.Published && !c.IsDeleted);

                if (!string.IsNullOrWhiteSpace(search))
                    query = query.Where(c => c.Title.Contains(search) || c.Description.Contains(search));

                if (categoryId.HasValue)
                    query = query.Where(c => c.CategoryId == categoryId.Value);

                if (level.HasValue)
                    query = query.Where(c => (int)c.Level == level.Value);

                var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name);

                var total = await query.CountAsync();
                var courses = await query
                    .OrderByDescending(c => c.PublishedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var enrolledCourseIds = await _db.Enrollments
                    .Where(e => e.StudentId == user!.Id)
                    .Select(e => e.CourseId)
                    .ToListAsync();

                ViewBag.EnrolledCourseIds = enrolledCourseIds;
                ViewBag.Categories = await _db.Categories.Where(c => c.IsActive && !c.IsDeleted).ToListAsync();
                ViewBag.CurrentPage = page;
                ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
                ViewBag.Search = search;
                ViewBag.CategoryId = categoryId;
                ViewBag.Level = level;
                ViewBag.Levels = Enum.GetValues<CourseLevel>();

                return View(courses);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل الدورات: " + ex.Message;
                return View(new List<Course>());
            }
        }

        public async Task<IActionResult> Details(int id)
        {
            try
            {
                var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name);
                var enrolledCourseIds = user == null
                    ? new List<int>()
                    : await _db.Enrollments
                        .Where(e => e.StudentId == user.Id)
                        .Select(e => e.CourseId)
                        .ToListAsync();

                // Unpublished courses are only visible to students already enrolled in them.
                var course = await _db.Courses
                    .Include(c => c.Category)
                    .Include(c => c.Instructor).ThenInclude(i => i!.User)
                    .Include(c => c.Modules.OrderBy(m => m.Order)).ThenInclude(m => m.Lessons.OrderBy(l => l.Order))
                    .Include(c => c.Reviews.Where(r => r.IsApproved)).ThenInclude(r => r.Student)
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted &&
                        (c.Status == CourseStatus.Published || enrolledCourseIds.Contains(c.Id)));

                if (course == null)
                {
                    TempData["Error"] = "الدورة غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                ViewBag.IsEnrolled = false;
                ViewBag.Enrollment = null;

                if (user != null)
                {
                    var enrollment = await _db.Enrollments
                        .FirstOrDefaultAsync(e => e.StudentId == user.Id && e.CourseId == id);
                    ViewBag.IsEnrolled = enrollment != null;
                    ViewBag.Enrollment = enrollment;
                }

                ViewBag.EnrolledCount = await _db.Enrollments
                    .CountAsync(e => e.CourseId == id && e.Status == EnrollmentStatus.Active);
                ViewBag.TotalReviews = course.Reviews.Count;
                ViewBag.AverageRating = course.Reviews.Any()
                    ? course.Reviews.Average(r => r.Rating)
                    : 0;

                return View(course);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        public IActionResult MyCourses()
        {
            return RedirectToAction("MyCourses", "Dashboard", new { area = "Student" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Enroll(int id)
        {
            try
            {
                var course = await _db.Courses
                    .FirstOrDefaultAsync(c => c.Id == id && c.Status == CourseStatus.Published && !c.IsDeleted);

                if (course == null)
                {
                    TempData["Error"] = "الدورة غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name);
                if (user == null) return Challenge();

                var existing = await _db.Enrollments
                    .AnyAsync(e => e.StudentId == user.Id && e.CourseId == id);

                if (existing)
                {
                    TempData["Warning"] = "أنت مسجل بالفعل في هذه الدورة";
                    return RedirectToAction("MyCourses", "Dashboard", new { area = "Student" });
                }

                var amount = course.DiscountPrice.HasValue && course.DiscountPrice < course.Price
                    ? course.DiscountPrice.Value : course.Price;

                var enrollment = new Enrollment
                {
                    StudentId = user.Id,
                    CourseId = id,
                    Status = EnrollmentStatus.Pending,
                    Source = EnrollmentSource.Web,
                    TotalAmount = amount,
                    PaidAmount = 0,
                    CreatedAt = DateTime.UtcNow
                };

                _db.Enrollments.Add(enrollment);
                await _db.SaveChangesAsync();

                return RedirectToAction("UploadPaymentProof", "Payments", new { area = "Student", enrollmentId = enrollment.Id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء التسجيل: " + ex.Message;
                return RedirectToAction(nameof(Details), new { id });
            }
        }
    }
}
