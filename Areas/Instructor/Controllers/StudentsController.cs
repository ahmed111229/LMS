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
    public class StudentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public StudentsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

        public async Task<IActionResult> Index(string? search, int? courseId, int page = 1)
        {
            const int pageSize = 20;
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            var courseIdsQuery = _db.Courses.Where(c => c.InstructorId == instructorId).Select(c => c.Id);

            if (courseId.HasValue)
                courseIdsQuery = courseIdsQuery.Where(c => c == courseId.Value);

            var query = _db.Enrollments
                .Where(e => courseIdsQuery.Contains(e.CourseId))
                .Include(e => e.Student)
                .Include(e => e.Course)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(e =>
                    e.Student.FirstName.Contains(search) ||
                    e.Student.LastName.Contains(search) ||
                    e.Student.Email!.Contains(search));

            var total = await query.CountAsync();
            var enrollments = await query
                .OrderByDescending(e => e.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Enrollments = enrollments;
            ViewBag.Courses = await _db.Courses.Where(c => c.InstructorId == instructorId).ToListAsync();
            ViewBag.CourseId = courseId;
            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.TotalStudents = total;
            ViewBag.ActiveStudents = enrollments.Count(e => e.Status == EnrollmentStatus.Active);
            ViewBag.PageTitle = "الطلاب المسجلين";
            return View();
        }
    }
}
