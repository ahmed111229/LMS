using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Controllers
{
    [AllowAnonymous]
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _db;

        public HomeController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var featuredCourses = await _db.Courses
                .Include(c => c.Category)
                .Include(c => c.Instructor).ThenInclude(i => i!.User)
                .Where(c => c.Status == CourseStatus.Published && c.IsFeatured)
                .OrderByDescending(c => c.CreatedAt)
                .Take(6)
                .ToListAsync();

            var categories = await _db.Categories
                .Where(c => c.IsActive && c.ParentCategoryId == null)
                .OrderBy(c => c.DisplayOrder)
                .ToListAsync();

            ViewBag.FeaturedCourses = featuredCourses;
            ViewBag.Categories = categories;
            ViewBag.TotalCourses = await _db.Courses.CountAsync(c => c.Status == CourseStatus.Published);
            ViewBag.TotalStudents = await _db.Enrollments.CountAsync();
            ViewBag.TotalInstructors = await _db.InstructorProfiles.CountAsync();

            return View();
        }

        public IActionResult About()
        {
            return View();
        }

        public IActionResult Contact()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult Error()
        {
            return View();
        }
    }
}