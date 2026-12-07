using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class InstructorsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public InstructorsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            const int pageSize = 20;

            var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == "Instructor");
            if (role == null)
            {
                ViewBag.Instructors = new List<ApplicationUser>();
                ViewBag.PageTitle = "إدارة المدربين";
                return View();
            }

            var roleId = role.Id;
            var baseQuery = from u in _db.Users
                            join ur in _db.UserRoles on u.Id equals ur.UserId
                            where ur.RoleId == roleId
                            select u;

            if (!string.IsNullOrWhiteSpace(search))
                baseQuery = baseQuery.Where(u =>
                    u.FirstName.Contains(search) ||
                    u.LastName.Contains(search) ||
                    u.Email!.Contains(search) ||
                    u.PhoneNumber!.Contains(search));

            var total = await baseQuery.CountAsync();
            var users = await baseQuery
                .OrderByDescending(u => u.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var userIds = users.Select(u => u.Id).ToList();
            var allProfiles = await _db.InstructorProfiles.ToListAsync();
            var instructorProfiles = allProfiles.Where(p => userIds.Contains(p.UserId)).ToList();
            var profileIds = instructorProfiles.Select(p => p.Id).ToHashSet();

            var allCourseCounts = await _db.Courses
                .GroupBy(c => c.InstructorId)
                .Select(g => new { InstructorProfileId = g.Key, Count = g.Count() })
                .ToListAsync();
            var courseCounts = allCourseCounts
                .Where(c => profileIds.Contains(c.InstructorProfileId))
                .ToDictionary(c => c.InstructorProfileId, c => c.Count);

            ViewBag.Instructors = users;
            ViewBag.Profiles = instructorProfiles.ToDictionary(p => p.UserId);
            ViewBag.CourseCounts = courseCounts;
            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.TotalInstructors = total;
            ViewBag.ActiveInstructors = users.Count(u => u.IsActive);
            ViewBag.PageTitle = "إدارة المدربين";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                TempData["Error"] = "المستخدم غير موجود";
                return RedirectToAction(nameof(Index));
            }

            user.IsActive = !user.IsActive;
            await _userManager.UpdateAsync(user);

            var action = user.IsActive ? "تفعيل" : "تعطيل";
            TempData["Success"] = $"تم {action} المدرب بنجاح";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                TempData["Error"] = "المستخدم غير موجود";
                return RedirectToAction(nameof(Index));
            }

            await _userManager.DeleteAsync(user);
            TempData["Success"] = $"تم حذف المدرب {user.FullName} بنجاح";
            return RedirectToAction(nameof(Index));
        }
    }
}
