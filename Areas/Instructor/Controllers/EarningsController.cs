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
    public class EarningsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public EarningsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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
            if (instructorId == 0) return RedirectToAction("Index", "Dashboard");

            var courseIdsQuery = _db.Courses
                .Where(c => c.InstructorId == instructorId)
                .Select(c => c.Id);

            var enrollments = await _db.Enrollments
                .Where(e => courseIdsQuery.Contains(e.CourseId) && e.Status == EnrollmentStatus.Active)
                .Include(e => e.Course)
                .ToListAsync();

            var totalRevenue = enrollments.Sum(e => e.PaidAmount);
            var totalStudents = enrollments.Count;
            var totalCourses = await courseIdsQuery.CountAsync();

            var payments = await _db.Payments
                .Where(p => p.Status == PaymentStatus.Completed && p.EnrollmentId != null)
                .Where(p => p.Enrollment!.Course.InstructorId == instructorId)
                .Include(p => p.Enrollment!).ThenInclude(e => e.Course)
                .OrderByDescending(p => p.PaidAt)
                .ToListAsync();

            var instructor = await _db.InstructorProfiles.FindAsync(instructorId);

            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.TotalStudents = totalStudents;
            ViewBag.TotalCourses = totalCourses;
            ViewBag.Payments = payments;
            ViewBag.PayType = instructor?.PayType ?? InstructorPayType.Hourly;
            ViewBag.PayRate = instructor?.PayRate ?? 0;
            ViewBag.PageTitle = "الأرباح";
            return View();
        }
    }
}
