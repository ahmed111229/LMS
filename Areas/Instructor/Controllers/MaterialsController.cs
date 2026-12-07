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
    public class MaterialsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        public MaterialsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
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

        public async Task<IActionResult> Index(int? courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            var courseIdsQuery = _db.Courses.Where(c => c.InstructorId == instructorId).Select(c => c.Id);

            var query = _db.CourseMaterials
                .Where(m => courseIdsQuery.Contains(m.CourseId))
                .Include(m => m.Course)
                .AsQueryable();

            if (courseId.HasValue)
                query = query.Where(m => m.CourseId == courseId.Value);

            var materials = await query.OrderByDescending(m => m.CreatedAt).ToListAsync();

            ViewBag.Materials = materials;
            ViewBag.Courses = await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync();
            ViewBag.CourseId = courseId;
            ViewBag.PageTitle = "الملفات التعليمية";
            return View();
        }

        public async Task<IActionResult> Create()
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            ViewBag.Courses = await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync();
            ViewBag.MaterialTypes = new List<SelectListItem>
            {
                new SelectListItem { Value = "1", Text = "مستند" },
                new SelectListItem { Value = "2", Text = "فيديو" },
                new SelectListItem { Value = "3", Text = "صوت" },
                new SelectListItem { Value = "4", Text = "صورة" },
                new SelectListItem { Value = "5", Text = "ملف مضغوط" }
            };
            ViewBag.PageTitle = "رفع ملف جديد";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int courseId, string title, int materialType, IFormFile file)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == instructorId);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "يرجى اختيار ملف";
                return RedirectToAction(nameof(Create));
            }

            var fileUrl = await FileUploadHelper.UploadFile(file, _env, "materials");
            var fileName = Path.GetFileName(fileUrl);

            var material = new CourseMaterial
            {
                CourseId = courseId,
                Title = title,
                FileName = Path.GetFileName(file.FileName),
                FileUrl = fileUrl,
                FileExtension = Path.GetExtension(file.FileName),
                FileSizeBytes = file.Length,
                Type = (MaterialType)materialType,
                CreatedAt = DateTime.UtcNow
            };

            _db.CourseMaterials.Add(material);
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم رفع الملف بنجاح";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var instructorId = await GetInstructorProfileId();
            var material = await _db.CourseMaterials
                .Include(m => m.Course)
                .FirstOrDefaultAsync(m => m.Id == id && m.Course.InstructorId == instructorId);
            if (material == null)
            {
                TempData["Error"] = "الملف غير موجود";
                return RedirectToAction(nameof(Index));
            }

            _db.CourseMaterials.Remove(material);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم حذف الملف بنجاح";
            return RedirectToAction(nameof(Index));
        }
    }
}
