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
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly ILogger<DashboardController> _logger;

        public DashboardController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            ILogger<DashboardController> logger)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.TotalUsers = await _db.Users.CountAsync();
            ViewBag.TotalCourses = await _db.Courses.CountAsync();
            ViewBag.TotalEnrollments = await _db.Enrollments.CountAsync();
            ViewBag.TotalPayments = await _db.Payments.CountAsync();
            ViewBag.TotalRevenue = await _db.Payments
                .Where(p => p.Status == PaymentStatus.Completed)
                .SumAsync(p => (decimal?)p.NetAmount) ?? 0;
            var students = await _userManager.GetUsersInRoleAsync("Student");
            var instructors = await _userManager.GetUsersInRoleAsync("Instructor");
            ViewBag.ActiveStudents = students.Count(u => u.IsActive);
            ViewBag.ActiveInstructors = instructors.Count(u => u.IsActive);
            ViewBag.PendingCourses = await _db.Courses.CountAsync(c => c.Status == CourseStatus.PendingReview);
            ViewBag.TodayEnrollments = await _db.Enrollments.CountAsync(e => e.CreatedAt.Date == DateTime.UtcNow.Date);
            ViewBag.RecentEnrollments = await _db.Enrollments
                .OrderByDescending(e => e.CreatedAt)
                .Take(10)
                .Include(e => e.Student)
                .Include(e => e.Course)
                .ToListAsync();
            ViewBag.RecentPayments = await _db.Payments
                .OrderByDescending(p => p.CreatedAt)
                .Take(10)
                .Include(p => p.User)
                .ToListAsync();
            ViewBag.TopCourses = await _db.Courses
                .OrderByDescending(c => c.Enrollments.Count)
                .Take(5)
                .ToListAsync();

            ViewBag.PageTitle = "لوحة التحكم";
            return View();
        }

        public async Task<IActionResult> Users(string? role, string? search, int page = 1)
        {
            const int pageSize = 20;

            var query = _db.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(u => u.FirstName.Contains(search) || u.LastName.Contains(search) || u.Email!.Contains(search) || u.PhoneNumber!.Contains(search));

            var totalUsers = await query.CountAsync();
            var users = await query.OrderBy(u => u.FirstName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var userRoles = new Dictionary<int, IList<string>>();
            foreach (var user in users)
                userRoles[user.Id] = await _userManager.GetRolesAsync(user);

            if (!string.IsNullOrEmpty(role))
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(role);
                var userIdsInRole = usersInRole.Select(u => u.Id).ToHashSet();
                users = users.Where(u => userIdsInRole.Contains(u.Id)).ToList();
                totalUsers = usersInRole.Count;
            }

            ViewBag.Users = users;
            ViewBag.UserRoles = userRoles;
            ViewBag.AllRoles = await _roleManager.Roles.ToListAsync();
            ViewBag.CurrentRole = role;
            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalUsers / (double)pageSize);
            ViewBag.PageTitle = "إدارة المستخدمين";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                TempData["Error"] = "المستخدم غير موجود";
                return RedirectToAction(nameof(Users));
            }

            if (!user.IsActive)
            {
                if (int.TryParse(_userManager.GetUserId(User), out var currentUserId) && user.Id == currentUserId)
                {
                    TempData["Error"] = "لا يمكن تعطيل حسابك الحالي";
                    return RedirectToAction(nameof(Users));
                }

                if ((await _userManager.GetRolesAsync(user)).Contains("Admin"))
                {
                    var otherActiveAdmins = (await _userManager.GetUsersInRoleAsync("Admin"))
                        .Count(u => u.Id != user.Id && u.IsActive);
                    if (otherActiveAdmins == 0)
                    {
                        TempData["Error"] = "لا يمكن تعطيل آخر مدير نشط";
                        return RedirectToAction(nameof(Users));
                    }
                }
            }

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                // Invalidate cookies issued before the deactivation took effect.
                if (!user.IsActive)
                    await _userManager.UpdateSecurityStampAsync(user);

                var status = user.IsActive ? "تفعيل" : "تعطيل";
                _logger.LogInformation("User {UserId} {Action} by admin", id, status);
                TempData["Success"] = $"تم {status} المستخدم بنجاح";
            }
            else
            {
                _logger.LogWarning("Failed to toggle status for user {UserId}", id);
                TempData["Error"] = "حدث خطأ أثناء تحديث حالة المستخدم";
            }

            return RedirectToAction(nameof(Users));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                TempData["Error"] = "المستخدم غير موجود";
                return RedirectToAction(nameof(Users));
            }

            if ((await _userManager.GetRolesAsync(user)).Contains("Admin"))
            {
                var otherAdmins = (await _userManager.GetUsersInRoleAsync("Admin"))
                    .Count(u => u.Id != user.Id);
                if (otherAdmins == 0)
                {
                    TempData["Error"] = "لا يمكن حذف آخر مدير في النظام";
                    return RedirectToAction(nameof(Users));
                }
            }

            _logger.LogWarning("User {UserId} ({Email}) deleted by admin", user.Id, user.Email);
            var result = await _userManager.DeleteAsync(user);
            if (result.Succeeded)
                TempData["Success"] = "تم حذف المستخدم بنجاح";
            else
                TempData["Error"] = "حدث خطأ أثناء حذف المستخدم";

            return RedirectToAction(nameof(Users));
        }
    }
}
