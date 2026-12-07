using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class AssignmentsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AssignmentsController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(int? courseId, int? instructorId)
        {
            var assignments = _db.Assignments
                .Include(a => a.Course)
                .Include(a => a.CreatedByInstructor).ThenInclude(i => i!.User)
                .AsQueryable();

            if (courseId.HasValue)
                assignments = assignments.Where(a => a.CourseId == courseId);

            if (instructorId.HasValue)
                assignments = assignments.Where(a => a.CreatedByInstructorId == instructorId);

            ViewBag.CourseId = courseId;
            ViewBag.InstructorId = instructorId;
            ViewBag.CourseList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                await _db.Courses.Include(c => c.Instructor).ThenInclude(i => i!.User).ToListAsync(), "Id", "Title", courseId);
            ViewBag.InstructorList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                await _db.InstructorProfiles.Include(i => i.User).ToListAsync(), "Id", "User.FullName", instructorId);

            ViewBag.PageTitle = "الواجبات";
            return View(await assignments.OrderByDescending(a => a.CreatedAt).ToListAsync());
        }

        public async Task<IActionResult> Submissions(int id)
        {
            var assignment = await _db.Assignments
                .Include(a => a.Course)
                .Include(a => a.CreatedByInstructor).ThenInclude(i => i!.User)
                .FirstOrDefaultAsync(a => a.Id == id);
            if (assignment == null) return NotFound();

            var submissions = await _db.AssignmentSubmissions
                .Where(s => s.AssignmentId == id)
                .Include(s => s.Student).ThenInclude(sp => sp.User)
                .Include(s => s.GradedByInstructor).ThenInclude(i => i!.User)
                .OrderByDescending(s => s.SubmittedAt)
                .ToListAsync();

            ViewBag.Assignment = assignment;
            ViewBag.PageTitle = $"تسليمات: {assignment.Title}";
            return View(submissions);
        }
    }
}
