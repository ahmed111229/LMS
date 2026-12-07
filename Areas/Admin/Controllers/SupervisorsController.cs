using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SupervisorsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;

        public SupervisorsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, RoleManager<ApplicationRole> roleManager)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public async Task<IActionResult> Index()
        {
            var supervisors = await _db.SupervisorProfiles
                .Include(s => s.User)
                .Include(s => s.CourseAssignments).ThenInclude(ca => ca.Course)
                .ToListAsync();

            ViewBag.Supervisors = supervisors;
            ViewBag.PageTitle = "إدارة المشرفين";
            return View();
        }

        public async Task<IActionResult> Create()
        {
            var users = await _db.Users
                .Where(u => !_db.SupervisorProfiles.Any(sp => sp.UserId == u.Id))
                .OrderBy(u => u.FirstName)
                .ToListAsync();

            ViewBag.Users = new SelectList(users, "Id", "FullName");
            ViewBag.PageTitle = "إضافة مشرف جديد";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int userId, string? title, string? bio)
        {
            try
            {
                var existing = await _db.SupervisorProfiles.AnyAsync(s => s.UserId == userId);
                if (existing)
                {
                    TempData["Error"] = "هذا المستخدم مشرف بالفعل";
                    return RedirectToAction(nameof(Index));
                }

                var profile = new SupervisorProfile
                {
                    UserId = userId,
                    Title = title,
                    Bio = bio,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                _db.SupervisorProfiles.Add(profile);
                await _db.SaveChangesAsync();

                var user = await _userManager.FindByIdAsync(userId.ToString());
                if (user != null && !await _userManager.IsInRoleAsync(user, "CourseSupervisor"))
                {
                    await _userManager.AddToRoleAsync(user, "CourseSupervisor");
                }

                TempData["Success"] = "تم إضافة المشرف بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var profile = await _db.SupervisorProfiles.Include(s => s.User).FirstOrDefaultAsync(s => s.Id == id);
            if (profile == null)
            {
                TempData["Error"] = "المشرف غير موجود";
                return RedirectToAction(nameof(Index));
            }

            profile.IsDeleted = true;
            profile.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم حذف المشرف";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> AssignCourses(int id)
        {
            var supervisor = await _db.SupervisorProfiles
                .Include(s => s.User)
                .Include(s => s.CourseAssignments).ThenInclude(ca => ca.Course)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (supervisor == null)
            {
                TempData["Error"] = "المشرف غير موجود";
                return RedirectToAction(nameof(Index));
            }

            var assignedIds = supervisor.CourseAssignments.Select(ca => ca.CourseId).ToHashSet();
            var allCourses = await _db.Courses.Where(c => !c.IsDeleted).OrderBy(c => c.Title).ToListAsync();

            ViewBag.Supervisor = supervisor;
            ViewBag.AllCourses = allCourses;
            ViewBag.AssignedIds = assignedIds;
            ViewBag.PageTitle = $"تسكين دورات: {supervisor.User?.FullName}";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignCourses(int id, int[] courseIds)
        {
            var supervisor = await _db.SupervisorProfiles
                .Include(s => s.CourseAssignments)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (supervisor == null)
            {
                TempData["Error"] = "المشرف غير موجود";
                return RedirectToAction(nameof(Index));
            }

            _db.CourseSupervisors.RemoveRange(supervisor.CourseAssignments);

            if (courseIds != null)
            {
                foreach (var cid in courseIds)
                {
                    _db.CourseSupervisors.Add(new CourseSupervisor
                    {
                        CourseId = cid,
                        SupervisorId = id,
                        IsPrimary = true
                    });
                }
            }

            await _db.SaveChangesAsync();
            TempData["Success"] = "تم تحديث الدورات المسندة";
            return RedirectToAction(nameof(Index));
        }
    }
}
