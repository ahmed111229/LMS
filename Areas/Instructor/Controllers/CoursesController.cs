using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;

namespace LMS.Areas.Instructor.Controllers
{
    [Area("Instructor")]
    [Authorize(Roles = "Instructor")]
    public class CoursesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        public CoursesController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env)
        {
            _db = db;
            _userManager = userManager;
            _env = env;
        }

        private async Task<int> GetInstructorProfileId()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var profile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            return profile?.Id ?? 0;
        }

        public async Task<IActionResult> Index(string? search, string? status, int page = 1)
        {
            const int pageSize = 12;
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0)
            {
                TempData["Error"] = "لم يتم العثور على ملف المدرب";
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }

            var query = _db.Courses
                .Where(c => c.InstructorId == instructorId && !c.IsDeleted)
                .Include(c => c.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(c => c.Title.Contains(search) || c.Code!.Contains(search));

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CourseStatus>(status, out var courseStatus))
                query = query.Where(c => c.Status == courseStatus);

            var total = await query.CountAsync();
            var courses = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(c => c.Category)
                .Include(c => c.Enrollments)
                .Include(c => c.Reviews)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.StatusFilter = status;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.PageTitle = "إدارة دوراتي";
            return View(courses);
        }

        public async Task<IActionResult> Details(int id)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses
                .Where(c => c.Id == id && c.InstructorId == instructorId)
                .Include(c => c.Category)
                .Include(c => c.Modules.OrderBy(m => m.Order)).ThenInclude(m => m.Lessons.OrderBy(l => l.Order))
                .Include(c => c.Modules).ThenInclude(m => m.Lessons).ThenInclude(l => l.Materials)
                .Include(c => c.Materials)
                .Include(c => c.Enrollments).ThenInclude(e => e.Student)
                .Include(c => c.Reviews).ThenInclude(r => r.Student)
                .Include(c => c.LiveSessions)
                .Include(c => c.Exams)
                .FirstOrDefaultAsync();

            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Course = course;
            ViewBag.TotalStudents = course.Enrollments.Count(e => e.Status == EnrollmentStatus.Active);
            ViewBag.TotalEnrollments = course.Enrollments.Count;
            ViewBag.TotalRevenue = course.Enrollments.Where(e => e.Status == EnrollmentStatus.Active).Sum(e => e.PaidAmount);
            ViewBag.AverageRating = course.Reviews.Where(r => r.IsApproved).Any()
                ? course.Reviews.Where(r => r.IsApproved).Average(r => r.Rating)
                : 0;
            ViewBag.PageTitle = course.Title;
            return View();
        }

        public async Task<IActionResult> Modules(int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses
                .Where(c => c.Id == courseId && c.InstructorId == instructorId)
                .Include(c => c.Modules.OrderBy(m => m.Order)).ThenInclude(m => m.Lessons.OrderBy(l => l.Order))
                .FirstOrDefaultAsync();

            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Course = course;
            ViewBag.PageTitle = $"المحتوى التعليمي: {course.Title}";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateModule(int courseId, string title, string? description, int order)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == instructorId);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var module = new CourseModule
                {
                    CourseId = courseId,
                    Title = title,
                    Description = description,
                    Order = order > 0 ? order : await _db.CourseModules.Where(m => m.CourseId == courseId).MaxAsync(m => (int?)m.Order) + 1 ?? 1
                };
                _db.CourseModules.Add(module);
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إضافة الوحدة بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(Modules), new { courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditModule(int id, int courseId, string title, string? description, int order)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var module = await _db.CourseModules
                .Include(m => m.Course)
                .FirstOrDefaultAsync(m => m.Id == id && m.Course.InstructorId == instructorId);

            if (module == null)
            {
                TempData["Error"] = "الوحدة غير موجودة";
                return RedirectToAction(nameof(Modules), new { courseId });
            }

            module.Title = title;
            module.Description = description;
            module.Order = order;
            module.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم تحديث الوحدة بنجاح";
            return RedirectToAction(nameof(Modules), new { courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteModule(int id, int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var module = await _db.CourseModules
                .Include(m => m.Course)
                .FirstOrDefaultAsync(m => m.Id == id && m.Course.InstructorId == instructorId);

            if (module == null)
            {
                TempData["Error"] = "الوحدة غير موجودة";
                return RedirectToAction(nameof(Modules), new { courseId });
            }

            _db.CourseModules.Remove(module);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم حذف الوحدة بنجاح";
            return RedirectToAction(nameof(Modules), new { courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateLesson(int moduleId, int courseId, string title, LessonType type, bool isFree)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var module = await _db.CourseModules
                .Include(m => m.Course)
                .FirstOrDefaultAsync(m => m.Id == moduleId && m.Course.InstructorId == instructorId);

            if (module == null)
            {
                TempData["Error"] = "الوحدة غير موجودة";
                return RedirectToAction(nameof(Modules), new { courseId });
            }

            try
            {
                var lesson = new Lesson
                {
                    ModuleId = moduleId,
                    Title = title,
                    Type = type,
                    IsFree = isFree,
                    Order = await _db.Lessons.Where(l => l.ModuleId == moduleId).CountAsync() + 1
                };
                _db.Lessons.Add(lesson);
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إضافة الدرس بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(Modules), new { courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditLesson(int id, int courseId, string title, LessonType type, bool isFree, bool isPublished, string? videoUrl, string? content)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var lesson = await _db.Lessons
                .Include(l => l.Module).ThenInclude(m => m.Course)
                .FirstOrDefaultAsync(l => l.Id == id && l.Module.Course.InstructorId == instructorId);

            if (lesson == null)
            {
                TempData["Error"] = "الدرس غير موجود";
                return RedirectToAction(nameof(Modules), new { courseId });
            }

            lesson.Title = title;
            lesson.Type = type;
            lesson.IsFree = isFree;
            lesson.IsPublished = isPublished;
            lesson.VideoUrl = videoUrl;
            lesson.Content = content;
            lesson.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم تحديث الدرس بنجاح";
            return RedirectToAction(nameof(Modules), new { courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteLesson(int id, int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var lesson = await _db.Lessons
                .Include(l => l.Module).ThenInclude(m => m.Course)
                .FirstOrDefaultAsync(l => l.Id == id && l.Module.Course.InstructorId == instructorId);

            if (lesson == null)
            {
                TempData["Error"] = "الدرس غير موجود";
                return RedirectToAction(nameof(Modules), new { courseId });
            }

            _db.Lessons.Remove(lesson);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم حذف الدرس بنجاح";
            return RedirectToAction(nameof(Modules), new { courseId });
        }

        public async Task<IActionResult> Materials(int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses
                .Where(c => c.Id == courseId && c.InstructorId == instructorId)
                .Include(c => c.Materials)
                .Include(c => c.Modules)
                .FirstOrDefaultAsync();

            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Course = course;
            ViewBag.PageTitle = $"الملفات: {course.Title}";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateMaterial(
            int courseId,
            string title,
            IFormFile? file,
            string? fileUrl,
            string? fileName,
            MaterialType type,
            int? moduleId,
            bool isPublic)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == instructorId);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            {
                TempData["Error"] = "عنوان المادة مطلوب (200 حرف كحد أقصى)";
                return RedirectToAction(nameof(Materials), new { courseId });
            }

            string storedUrl;
            string storedName;
            long storedSize;
            try
            {
                if (file != null && file.Length > 0)
                {
                    storedUrl = await FileUploadHelper.UploadFile(file, _env, "materials");
                    storedName = SanitizeFileName(file.FileName);
                    storedSize = file.Length;
                }
                else
                {
                    // Direct URLs are accepted but strictly scheme-checked so a
                    // stored javascript:/data: value can never become an XSS sink.
                    storedUrl = NormalizeMaterialUrl(fileUrl);
                    storedName = SanitizeFileName(fileName);
                    storedSize = 0;
                }
            }
            catch (ArgumentException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Materials), new { courseId });
            }

            try
            {
                var material = new CourseMaterial
                {
                    CourseId = courseId,
                    Title = title.Trim(),
                    FileUrl = storedUrl,
                    FileName = storedName,
                    Type = type,
                    ModuleId = moduleId,
                    IsPublic = isPublic,
                    FileExtension = Path.GetExtension(storedUrl).ToLowerInvariant(),
                    FileSizeBytes = storedSize
                };
                _db.CourseMaterials.Add(material);
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إضافة الملف بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(Materials), new { courseId });
        }

        private static string NormalizeMaterialUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("الرابط أو الملف مطلوب");

            url = url.Trim();
            if (url.Length > 500 || url.Any(char.IsControl) || url.Contains('\\') || url.StartsWith("//"))
                throw new ArgumentException("الرابط غير صالح");

            if (!url.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    throw new ArgumentException("الرابط غير صالح؛ يُسمح بـ http/https فقط");
            }

            return url;
        }

        private static string SanitizeFileName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "material";
            var safe = Path.GetFileName(name.Replace('\\', '/'));
            safe = new string(safe.Where(c => !char.IsControl(c)).ToArray());
            return safe.Length > 200 ? safe[^200..] : safe;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMaterial(int id, int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var material = await _db.CourseMaterials
                .Include(m => m.Course)
                .FirstOrDefaultAsync(m => m.Id == id && m.Course.InstructorId == instructorId);

            if (material == null)
            {
                TempData["Error"] = "الملف غير موجود";
                return RedirectToAction(nameof(Materials), new { courseId });
            }

            _db.CourseMaterials.Remove(material);
            await _db.SaveChangesAsync();
            // Best-effort cleanup of the physical file; never block on storage errors.
            FileUploadHelper.DeleteFile(material.FileUrl, _env);
            TempData["Success"] = "تم حذف الملف بنجاح";
            return RedirectToAction(nameof(Materials), new { courseId });
        }

        private static string GetLevelText(CourseLevel level) => level switch
        {
            CourseLevel.Beginner => "مبتدئ",
            CourseLevel.Intermediate => "متوسط",
            CourseLevel.Advanced => "متقدم",
            CourseLevel.Expert => "خبير",
            _ => level.ToString()
        };

        private static string GetTypeText(CourseType type) => type switch
        {
            CourseType.Recorded => "مسجلة",
            CourseType.Live => "مباشرة",
            CourseType.Hybrid => "مدمجة",
            _ => type.ToString()
        };
    }
}
