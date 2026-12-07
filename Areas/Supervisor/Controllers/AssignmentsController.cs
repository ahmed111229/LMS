using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Supervisor.Controllers
{
    [Area("Supervisor")]
    [Authorize(Roles = "CourseSupervisor")]
    public class AssignmentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public AssignmentsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        private async Task<int> GetSupervisorProfileId()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var profile = await _db.SupervisorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            return profile?.Id ?? 0;
        }

        private IQueryable<int> GetAssignedCourseIdsQuery(int supervisorId)
        {
            return _db.CourseSupervisors
                .Where(cs => cs.SupervisorId == supervisorId)
                .Select(cs => cs.CourseId);
        }

        public async Task<IActionResult> Index(int? courseId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);

            var assignments = _db.Assignments
                .Where(a => courseIdsQuery.Contains(a.CourseId))
                .Include(a => a.Course)
                .Include(a => a.CreatedByInstructor).ThenInclude(i => i!.User)
                .AsQueryable();

            if (courseId.HasValue)
                assignments = assignments.Where(a => a.CourseId == courseId);

            ViewBag.CourseId = courseId;
            ViewBag.CourseList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                await _db.Courses.Where(c => courseIdsQuery.Contains(c.Id)).ToListAsync(), "Id", "Title", courseId);
            ViewBag.PageTitle = "الواجبات";
            return View(await assignments.OrderByDescending(a => a.CreatedAt).ToListAsync());
        }

        public async Task<IActionResult> Submissions(int id)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);

            var assignment = await _db.Assignments
                .Include(a => a.Course)
                .FirstOrDefaultAsync(a => a.Id == id && courseIdsQuery.Contains(a.CourseId));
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
