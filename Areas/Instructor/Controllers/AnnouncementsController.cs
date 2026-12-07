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
    public class AnnouncementsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public AnnouncementsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

        public async Task<IActionResult> Index(int? courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            var courseIdsQuery = _db.Courses.Where(c => c.InstructorId == instructorId).Select(c => c.Id);

            var query = _db.Announcements
                .Where(a => a.CourseId != null && courseIdsQuery.Contains(a.CourseId.Value))
                .Include(a => a.Course)
                .AsQueryable();

            if (courseId.HasValue)
                query = query.Where(a => a.CourseId == courseId.Value);

            var announcements = await query.OrderByDescending(a => a.CreatedAt).ToListAsync();

            ViewBag.Announcements = announcements;
            ViewBag.Courses = await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync();
            ViewBag.CourseId = courseId;
            ViewBag.PageTitle = "الإعلانات";
            return View();
        }

        public async Task<IActionResult> Create()
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            ViewBag.Courses = await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync();
            ViewBag.PageTitle = "إعلان جديد";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int courseId, string title, string content, AnnouncementType type, AnnouncementPriority priority, bool sendNotification)
        {
            var instructorId = await GetInstructorProfileId();
            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == instructorId);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            var userId = int.Parse(_userManager.GetUserId(User)!);
            var announcement = new Announcement
            {
                CourseId = courseId,
                Title = title,
                Content = content,
                Type = type,
                Priority = priority,
                SendNotification = sendNotification,
                IsPublished = true,
                AuthorId = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.Announcements.Add(announcement);
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم نشر الإعلان بنجاح";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var instructorId = await GetInstructorProfileId();
            var announcement = await _db.Announcements
                .Include(a => a.Course)
                .FirstOrDefaultAsync(a => a.Id == id && a.Course != null && a.Course.InstructorId == instructorId);
            if (announcement == null)
            {
                TempData["Error"] = "الإعلان غير موجود";
                return RedirectToAction(nameof(Index));
            }

            _db.Announcements.Remove(announcement);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم حذف الإعلان بنجاح";
            return RedirectToAction(nameof(Index));
        }
    }
}
