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
    public class ScheduleController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public ScheduleController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

        public async Task<IActionResult> Index()
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var courseIds = _db.Courses.Where(c => c.InstructorId == instructorId).Select(c => c.Id);

            var schedules = await _db.CourseSchedules
                .Where(s => courseIds.Contains(s.CourseId))
                .Include(s => s.Course)
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartTime)
                .ToListAsync();

            var days = new[] { DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
            var grouped = days.ToDictionary(d => d, d => schedules.Where(s => s.DayOfWeek == d).ToList());
            ViewBag.Grouped = grouped;
            ViewBag.PageTitle = "الجدول الأسبوعي";
            return View();
        }
    }
}
