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
    public class AssignmentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        public AssignmentsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
        {
            _db = db;
            _userManager = userManager;
            _env = env;
        }

        private Task<string?> SaveFileAsync(IFormFile file, string folder) =>
            FileUploadHelper.UploadOptionalFile(file, _env, folder);

        private async Task<int> GetInstructorProfileId()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var profile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            return profile?.Id ?? 0;
        }

        public async Task<IActionResult> Index(int? courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var courseIds = _db.Courses.Where(c => c.InstructorId == instructorId).Select(c => c.Id);

            var assignments = _db.Assignments
                .Where(a => courseIds.Contains(a.CourseId))
                .Include(a => a.Course)
                .AsQueryable();

            if (courseId.HasValue)
                assignments = assignments.Where(a => a.CourseId == courseId);

            ViewBag.CourseId = courseId;
            ViewBag.CourseList = new SelectList(await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync(), "Id", "Title", courseId);
            ViewBag.PageTitle = "الواجبات";
            return View(await assignments.OrderByDescending(a => a.CreatedAt).ToListAsync());
        }

        public async Task<IActionResult> Create(int? courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            ViewBag.CourseList = new SelectList(await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync(), "Id", "Title", courseId);
            ViewBag.PageTitle = "إضافة واجب جديد";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Assignment model, IFormFile? attachment, int? courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            ModelState.Remove(nameof(Assignment.Course));
            ModelState.Remove(nameof(Assignment.CreatedByInstructor));
            ModelState.Remove(nameof(Assignment.Submissions));

            if (!ModelState.IsValid)
            {
                ViewBag.CourseList = new SelectList(await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync(), "Id", "Title", model.CourseId);
                ViewBag.PageTitle = "إضافة واجب جديد";
                return View(model);
            }

            var ownsCourse = await _db.Courses
                .AnyAsync(c => c.Id == model.CourseId && c.InstructorId == instructorId);
            if (!ownsCourse) return Forbid();

            if (attachment != null)
                model.AttachmentUrl = await SaveFileAsync(attachment, "assignments");

            model.CreatedByInstructorId = instructorId;
            _db.Assignments.Add(model);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم إضافة الواجب بنجاح";
            return RedirectToAction(nameof(Index), new { courseId });
        }

        public async Task<IActionResult> Edit(int id)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var assignment = await _db.Assignments
                .Include(a => a.Course)
                .FirstOrDefaultAsync(a => a.Id == id && a.CreatedByInstructorId == instructorId);

            if (assignment == null) return NotFound();

            ViewBag.CourseList = new SelectList(await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync(), "Id", "Title", assignment.CourseId);
            ViewBag.PageTitle = "تعديل الواجب";
            return View(assignment);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Assignment model, IFormFile? attachment)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var assignment = await _db.Assignments
                .FirstOrDefaultAsync(a => a.Id == id && a.CreatedByInstructorId == instructorId);
            if (assignment == null) return NotFound();

            ModelState.Remove(nameof(Assignment.Course));
            ModelState.Remove(nameof(Assignment.CreatedByInstructor));
            ModelState.Remove(nameof(Assignment.Submissions));

            if (!ModelState.IsValid)
            {
                ViewBag.CourseList = new SelectList(await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync(), "Id", "Title", model.CourseId);
                ViewBag.PageTitle = "تعديل الواجب";
                return View(model);
            }

            if (attachment != null)
                assignment.AttachmentUrl = await SaveFileAsync(attachment, "assignments");

            if (model.CourseId != assignment.CourseId)
            {
                var ownsTargetCourse = await _db.Courses
                    .AnyAsync(c => c.Id == model.CourseId && c.InstructorId == instructorId);
                if (!ownsTargetCourse) return Forbid();
            }

            assignment.Title = model.Title;
            assignment.Description = model.Description;
            assignment.CourseId = model.CourseId;
            assignment.MaxScore = model.MaxScore;
            assignment.DueDate = model.DueDate;
            assignment.IsPublished = model.IsPublished;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم تعديل الواجب بنجاح";
            return RedirectToAction(nameof(Index), new { courseId = assignment.CourseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var assignment = await _db.Assignments
                .FirstOrDefaultAsync(a => a.Id == id && a.CreatedByInstructorId == instructorId);
            if (assignment == null) return NotFound();

            _db.Assignments.Remove(assignment);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم حذف الواجب";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Submissions(int id)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var assignment = await _db.Assignments
                .Include(a => a.Course)
                .FirstOrDefaultAsync(a => a.Id == id && a.CreatedByInstructorId == instructorId);
            if (assignment == null) return NotFound();

            var submissions = await _db.AssignmentSubmissions
                .Where(s => s.AssignmentId == id)
                .Include(s => s.Student).ThenInclude(sp => sp.User)
                .OrderByDescending(s => s.SubmittedAt)
                .ToListAsync();

            ViewBag.Assignment = assignment;
            ViewBag.PageTitle = $"تسليمات: {assignment.Title}";
            return View(submissions);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Grade(int id, decimal? score, string? feedback)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var submission = await _db.AssignmentSubmissions
                .Include(s => s.Assignment)
                .FirstOrDefaultAsync(s => s.Id == id && s.Assignment.CreatedByInstructorId == instructorId);
            if (submission == null) return NotFound();

            submission.Score = score;
            submission.Feedback = feedback;
            submission.GradedAt = DateTime.UtcNow;
            submission.GradedByInstructorId = instructorId;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم تصحيح التسليم";
            return RedirectToAction(nameof(Submissions), new { id = submission.AssignmentId });
        }
    }
}
