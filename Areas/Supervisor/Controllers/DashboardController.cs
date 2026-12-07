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
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public DashboardController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

        public async Task<IActionResult> Index()
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var courseIdsQuery = _db.CourseSupervisors
                .Where(cs => cs.SupervisorId == supervisorId)
                .Select(cs => cs.CourseId);

            var courses = await _db.Courses
                .Where(c => courseIdsQuery.Contains(c.Id))
                .Include(c => c.Instructor).ThenInclude(i => i!.User)
                .ToListAsync();

            var todaySessions = await _db.LiveSessions
                .Where(s => courseIdsQuery.Contains(s.CourseId) && s.ScheduledStartTime.Date == DateTime.UtcNow.Date)
                .Include(s => s.Course)
                .ToListAsync();

            var totalStudents = await _db.Enrollments
                .Where(e => courseIdsQuery.Contains(e.CourseId) && e.Status == EnrollmentStatus.Active)
                .CountAsync();

            ViewBag.Courses = courses;
            ViewBag.TodaySessions = todaySessions;
            ViewBag.TotalCourses = courses.Count;
            ViewBag.TotalStudents = totalStudents;
            ViewBag.TotalSessions = todaySessions.Count;
            ViewBag.PageTitle = "لوحة المشرف";
            return View();
        }
    }
}
