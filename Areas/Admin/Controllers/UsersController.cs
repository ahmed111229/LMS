using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;
using LMS.Services;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly ILogger<UsersController> _logger;
        private readonly IAuditLogger _audit;

        public UsersController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            ILogger<UsersController> logger,
            IAuditLogger audit)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
            _audit = audit;
        }

        // Prevents privilege escalation/self-lockout and ensures at least one
        // active administrator always remains.
        private async Task<string?> ValidateRoleChangeAsync(ApplicationUser target, string newRole)
        {
            if (!await _roleManager.RoleExistsAsync(newRole))
                return "الدور المحدد غير صالح";

            if (int.TryParse(_userManager.GetUserId(User), out var currentUserId) &&
                target.Id == currentUserId && newRole != "Admin")
                return "لا يمكن تغيير دورك الحالي";

            var currentRoles = await _userManager.GetRolesAsync(target);
            if (currentRoles.Contains("Admin") && newRole != "Admin")
            {
                var otherActiveAdmins = (await _userManager.GetUsersInRoleAsync("Admin"))
                    .Count(u => u.Id != target.Id && u.IsActive);
                if (otherActiveAdmins == 0)
                    return "لا يمكن إزالة صلاحية المدير من آخر مدير نشط";
            }

            return null;
        }

        public async Task<IActionResult> Index(string? role, string? search, int page = 1)
        {
            const int pageSize = 20;

            var query = _db.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(u =>
                    u.FirstName.Contains(search) ||
                    u.LastName.Contains(search) ||
                    u.Email!.Contains(search) ||
                    u.PhoneNumber!.Contains(search) ||
                    u.UserName!.Contains(search));

            var totalUsers = await query.CountAsync();
            var users = await query
                .OrderByDescending(u => u.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var userRoles = new Dictionary<int, IList<string>>();
            foreach (var user in users)
                userRoles[user.Id] = await _userManager.GetRolesAsync(user);

            if (!string.IsNullOrEmpty(role))
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(role);
                var userIds = usersInRole.Select(u => u.Id).ToHashSet();
                users = users.Where(u => userIds.Contains(u.Id)).ToList();
                totalUsers = usersInRole.Count;
            }

            ViewBag.Users = users!;
            ViewBag.UserRoles = userRoles!;
            ViewBag.AllRoles = await _roleManager.Roles.ToListAsync();
            ViewBag.CurrentRole = role;
            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalUsers / (double)pageSize);
            ViewBag.PageTitle = "إدارة المستخدمين";
            return View();
        }

        public IActionResult Create()
        {
            ViewBag.PageTitle = "إنشاء مستخدم جديد";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string firstName, string lastName, string email, string? phoneNumber, string password, string role, bool isActive)
        {
            try
            {
                var existingUser = await _userManager.FindByEmailAsync(email);
                if (existingUser != null)
                {
                    TempData["Error"] = "البريد الإلكتروني مستخدم بالفعل";
                    return RedirectToAction(nameof(Create));
                }

                var user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    FirstName = firstName,
                    LastName = lastName,
                    PhoneNumber = phoneNumber,
                    IsActive = isActive,
                    EmailConfirmed = true
                };

                var result = await _userManager.CreateAsync(user, password);
                if (!result.Succeeded)
                {
                    TempData["Error"] = string.Join(" | ", result.Errors.Select(e => e.Description));
                    return RedirectToAction(nameof(Create));
                }

                await _userManager.AddToRoleAsync(user, role);

                if (role == "Instructor")
                {
                    _db.InstructorProfiles.Add(new InstructorProfile
                    {
                        UserId = user.Id,
                        InstructorCode = $"INS-{DateTime.UtcNow:yyyyMMdd}-{user.Id}",
                        HireDate = DateTime.UtcNow,
                        IsVerified = true
                    });
                }
                else if (role == "Student")
                {
                    _db.StudentProfiles.Add(new StudentProfile
                    {
                        UserId = user.Id,
                        StudentCode = $"STU-{DateTime.UtcNow:yyyyMMdd}-{user.Id}",
                        EnrollmentDate = DateTime.UtcNow,
                        IsVerified = true
                    });
                }
                else if (role == "CourseSupervisor")
                {
                    _db.SupervisorProfiles.Add(new SupervisorProfile
                    {
                        UserId = user.Id,
                        Title = "مشرف دورة",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    });
                }

                await _db.SaveChangesAsync();

                _logger.LogInformation("New user created by admin: {UserId} ({Email}), role: {Role}", user.Id, user.Email, role);
                TempData["Success"] = $"تم إنشاء المستخدم {firstName} {lastName} بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء إنشاء المستخدم: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        public async Task<IActionResult> Edit(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                TempData["Error"] = "المستخدم غير موجود";
                return RedirectToAction(nameof(Index));
            }

            var roles = await _userManager.GetRolesAsync(user);
            var instructorProfile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == id);
            var studentProfile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == id);

            ViewBag.User = user;
            ViewBag.UserRoles = roles;
            ViewBag.CurrentRole = roles.FirstOrDefault() ?? "Student";
            ViewBag.AllRoles = await _roleManager.Roles.ToListAsync();
            ViewBag.InstructorProfile = instructorProfile;
            ViewBag.StudentProfile = studentProfile;
            ViewBag.PageTitle = $"تعديل: {user.FullName}";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, string firstName, string lastName, string? phoneNumber, bool isActive, string role, string? instructorCode, string? studentCode, string? title, string? bio)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(id.ToString());
                if (user == null)
                {
                    TempData["Error"] = "المستخدم غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                var roleError = await ValidateRoleChangeAsync(user, role);
                if (roleError != null)
                {
                    TempData["Error"] = roleError;
                    return RedirectToAction(nameof(Edit), new { id });
                }

                user.FirstName = firstName;
                user.LastName = lastName;
                user.PhoneNumber = phoneNumber;
                user.IsActive = isActive;

                var updateResult = await _userManager.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    TempData["Error"] = string.Join(" | ", updateResult.Errors.Select(e => e.Description));
                    return RedirectToAction(nameof(Edit), new { id });
                }

                var currentRoles = await _userManager.GetRolesAsync(user);
                if (!currentRoles.Contains(role))
                {
                    await _userManager.RemoveFromRolesAsync(user, currentRoles);
                    await _userManager.AddToRoleAsync(user, role);
                    _audit.Log("User.RoleChanged", $"User:{id}", $"{string.Join(",", currentRoles)} -> {role}");
                }

                if (role == "Instructor")
                {
                    var profile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == id);
                    if (profile == null)
                    {
                        profile = new InstructorProfile
                        {
                            UserId = id,
                            InstructorCode = instructorCode ?? $"INS-{DateTime.UtcNow:yyyyMMdd}-{id}",
                            Title = title,
                            Bio = bio,
                            HireDate = DateTime.UtcNow,
                            IsVerified = true
                        };
                        _db.InstructorProfiles.Add(profile);
                    }
                    else
                    {
                        profile.InstructorCode = instructorCode;
                        profile.Title = title;
                        profile.Bio = bio;
                        profile.UpdatedAt = DateTime.UtcNow;
                    }
                }
                else if (role == "Student")
                {
                    var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == id);
                    if (profile == null)
                    {
                        profile = new StudentProfile
                        {
                            UserId = id,
                            StudentCode = studentCode ?? $"STU-{DateTime.UtcNow:yyyyMMdd}-{id}",
                            Bio = bio,
                            EnrollmentDate = DateTime.UtcNow,
                            IsVerified = true
                        };
                        _db.StudentProfiles.Add(profile);
                    }
                    else
                    {
                        profile.StudentCode = studentCode;
                        profile.Bio = bio;
                        profile.UpdatedAt = DateTime.UtcNow;
                    }
                }
                else if (role == "CourseSupervisor")
                {
                    var profile = await _db.SupervisorProfiles.FirstOrDefaultAsync(p => p.UserId == id);
                    if (profile == null)
                    {
                        profile = new SupervisorProfile
                        {
                            UserId = id,
                            Title = title,
                            Bio = bio,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow
                        };
                        _db.SupervisorProfiles.Add(profile);
                    }
                    else
                    {
                        profile.Title = title;
                        profile.Bio = bio;
                        profile.UpdatedAt = DateTime.UtcNow;
                    }
                }

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث المستخدم بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تحديث المستخدم: {ex.Message}";
                return RedirectToAction(nameof(Edit), new { id });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(id.ToString());
                if (user == null)
                {
                    TempData["Error"] = "المستخدم غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                var adminCount = (await _userManager.GetUsersInRoleAsync("Admin")).Count;
                if (adminCount <= 1 && await _userManager.IsInRoleAsync(user, "Admin"))
                {
                    TempData["Error"] = "لا يمكن حذف آخر مشرف في النظام";
                    return RedirectToAction(nameof(Index));
                }

                var result = await _userManager.DeleteAsync(user);
                if (result.Succeeded)
                {
                    _logger.LogWarning("User {UserId} ({Email}) deleted by admin", user.Id, user.Email);
                    _audit.Log("User.Deleted", $"User:{user.Id}", user.Email);
                    TempData["Success"] = $"تم حذف المستخدم {user.FullName} بنجاح";
                }
                else
                {
                    TempData["Error"] = string.Join(" | ", result.Errors.Select(e => e.Description));
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء حذف المستخدم: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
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

            if (!user.IsActive)
            {
                if (int.TryParse(_userManager.GetUserId(User), out var currentUserId) && user.Id == currentUserId)
                {
                    TempData["Error"] = "لا يمكن تعطيل حسابك الحالي";
                    return RedirectToAction(nameof(Index));
                }

                if ((await _userManager.GetRolesAsync(user)).Contains("Admin"))
                {
                    var otherActiveAdmins = (await _userManager.GetUsersInRoleAsync("Admin"))
                        .Count(u => u.Id != user.Id && u.IsActive);
                    if (otherActiveAdmins == 0)
                    {
                        TempData["Error"] = "لا يمكن تعطيل آخر مدير نشط";
                        return RedirectToAction(nameof(Index));
                    }
                }
            }

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                // A disabled user must not keep using cookies issued before deactivation.
                if (!user.IsActive)
                    await _userManager.UpdateSecurityStampAsync(user);

                var action = user.IsActive ? "تفعيل" : "تعطيل";
                _audit.Log(user.IsActive ? "User.Activated" : "User.Deactivated", $"User:{user.Id}");
                TempData["Success"] = $"تم {action} المستخدم بنجاح";
            }
            else
            {
                TempData["Error"] = "حدث خطأ أثناء تغيير حالة المستخدم";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignRole(int userId, string role)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(userId.ToString());
                if (user == null)
                {
                    TempData["Error"] = "المستخدم غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                var roleError = await ValidateRoleChangeAsync(user, role);
                if (roleError != null)
                {
                    TempData["Error"] = roleError;
                    return RedirectToAction(nameof(Index));
                }

                var currentRoles = await _userManager.GetRolesAsync(user);
                await _userManager.RemoveFromRolesAsync(user, currentRoles);
                await _userManager.AddToRoleAsync(user, role);

                _logger.LogInformation("Role changed for user {UserId}: {OldRole} → {NewRole}", userId, string.Join(",", currentRoles), role);

                if (role == "Instructor")
                {
                    var profile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
                    if (profile == null)
                    {
                        _db.InstructorProfiles.Add(new InstructorProfile
                        {
                            UserId = userId,
                            InstructorCode = $"INS-{DateTime.UtcNow:yyyyMMdd}-{userId}",
                            HireDate = DateTime.UtcNow,
                            IsVerified = true
                        });
                        await _db.SaveChangesAsync();
                    }
                }
                else if (role == "Student")
                {
                    var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
                    if (profile == null)
                    {
                        _db.StudentProfiles.Add(new StudentProfile
                        {
                            UserId = userId,
                            StudentCode = $"STU-{DateTime.UtcNow:yyyyMMdd}-{userId}",
                            EnrollmentDate = DateTime.UtcNow,
                            IsVerified = true
                        });
                        await _db.SaveChangesAsync();
                    }
                }

                TempData["Success"] = $"تم تعيين دور {role} للمستخدم {user.FullName} بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تعيين الدور: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(int id, string newPassword)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(id.ToString());
                if (user == null)
                {
                    TempData["Error"] = "المستخدم غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var result = await _userManager.ResetPasswordAsync(user, token, newPassword);

                if (result.Succeeded)
                {
                    _logger.LogInformation("Password reset for user {UserId} by admin", id);
                    TempData["Success"] = "تم إعادة تعيين كلمة المرور بنجاح";
                }
                else
                {
                    TempData["Error"] = string.Join(" | ", result.Errors.Select(e => e.Description));
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء إعادة تعيين كلمة المرور: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
