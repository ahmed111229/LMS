using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;

namespace LMS.Areas.Student.Controllers
{
    [Area("Student")]
    [Authorize(Roles = "Student")]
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

        private int GetUserId() => int.Parse(_userManager.GetUserId(User)!);

        private Task<string?> SaveFileAsync(IFormFile? file, string folder) =>
            FileUploadHelper.UploadOptionalFile(file, _env, folder);

        public async Task<IActionResult> Index()
        {
            var userId = GetUserId();
            var student = await _db.StudentProfiles.FirstOrDefaultAsync(s => s.UserId == userId);
            var studentId = student?.Id ?? 0;

            var enrolledCourseIds = _db.Enrollments
                .Where(e => e.StudentId == userId && e.Status == EnrollmentStatus.Active)
                .Select(e => e.CourseId);

            var assignments = await _db.Assignments
                .Where(a => enrolledCourseIds.Contains(a.CourseId) && a.IsPublished)
                .Include(a => a.Course)
                .Include(a => a.Submissions.Where(s => s.StudentId == studentId))
                .OrderByDescending(a => a.DueDate)
                .ToListAsync();

            ViewBag.StudentId = studentId;
            ViewBag.PageTitle = "الواجبات";
            return View(assignments);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int assignmentId, IFormFile? file, string? notes)
        {
            var userId = GetUserId();
            var student = await _db.StudentProfiles.FirstOrDefaultAsync(s => s.UserId == userId);
            if (student == null) return Forbid();

            var assignment = await _db.Assignments.FindAsync(assignmentId);
            if (assignment == null || !assignment.IsPublished) return NotFound();

            var isEnrolled = await _db.Enrollments
                .AnyAsync(e => e.StudentId == userId && e.CourseId == assignment.CourseId &&
                               e.Status == EnrollmentStatus.Active && !e.IsDeleted);
            if (!isEnrolled) return Forbid();

            var alreadySubmitted = await _db.AssignmentSubmissions
                .AnyAsync(s => s.AssignmentId == assignmentId && s.StudentId == student.Id);
            if (alreadySubmitted)
            {
                TempData["Error"] = "لقد قمت بتسليم هذا الواجب مسبقاً";
                return RedirectToAction(nameof(Index));
            }

            var fileUrl = await SaveFileAsync(file, "submissions");

            var submission = new AssignmentSubmission
            {
                AssignmentId = assignmentId,
                StudentId = student.Id,
                FileUrl = fileUrl,
                Notes = notes,
                SubmittedAt = DateTime.UtcNow,
                IsLate = assignment.DueDate.HasValue && DateTime.UtcNow > assignment.DueDate.Value
            };
            _db.AssignmentSubmissions.Add(submission);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم تسليم الواجب بنجاح";
            return RedirectToAction(nameof(Index));
        }
    }
}
