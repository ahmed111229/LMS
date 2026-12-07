using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using LMS.Models.ViewModels;
using LMS.Services;

namespace LMS.Controllers
{
    [Authorize]
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AccountController> _logger;
        private readonly IWebHostEnvironment _env;
        private readonly IEmailService _emailService;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ApplicationDbContext db,
            ILogger<AccountController> logger,
            IWebHostEnvironment env,
            IEmailService emailService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _db = db;
            _logger = logger;
            _env = env;
            _emailService = emailService;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                _logger.LogWarning("Login attempt with non-existent email: {Email}", model.Email);
                ModelState.AddModelError("", "البريد الإلكتروني أو كلمة المرور غير صحيحة");
                return View(model);
            }

            if (!user.IsActive)
            {
                _logger.LogWarning("Login attempt for deactivated user: {UserId}", user.Id);
                ModelState.AddModelError("", "هذا الحساب غير نشط. يرجى التواصل مع الإدارة");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                _logger.LogInformation("User {UserId} ({Email}) logged in successfully", user.Id, user.Email);
                user.LastLoginAt = DateTime.UtcNow;
                await _userManager.UpdateAsync(user);

                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Contains("Admin"))
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
                if (roles.Contains("Instructor"))
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                if (roles.Contains("CourseSupervisor"))
                    return RedirectToAction("Index", "Dashboard", new { area = "Supervisor" });
                if (roles.Contains("Student"))
                    return RedirectToAction("Index", "Dashboard", new { area = "Student" });

                return LocalRedirect(returnUrl ?? "/");
            }

            if (result.IsLockedOut)
            {
                _logger.LogWarning("Account locked out: {UserId} ({Email})", user.Id, user.Email);
                ModelState.AddModelError("", "الحساب مقفل. يرجى المحاولة بعد 15 دقيقة");
                return View(model);
            }

            _logger.LogWarning("Failed login attempt for user {UserId} ({Email})", user.Id, user.Email);
            ModelState.AddModelError("", "البريد الإلكتروني أو كلمة المرور غير صحيحة");
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("register")]
        public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid) return View(model);

            var existingUser = await _userManager.FindByEmailAsync(model.Email);
            if (existingUser != null)
            {
                ModelState.AddModelError("Email", "البريد الإلكتروني مستخدم بالفعل");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FirstName = model.FirstName,
                LastName = model.LastName,
                PhoneNumber = model.PhoneNumber,
                IsActive = true,
                EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (result.Succeeded)
            {
                _logger.LogInformation("New user registered: {UserId} ({Email})", user.Id, user.Email);
                await _userManager.AddToRoleAsync(user, "Student");

                var profile = new StudentProfile
                {
                    UserId = user.Id,
                    StudentCode = $"STU-{DateTime.UtcNow:yyyyMMdd}-{user.Id}",
                    EnrollmentDate = DateTime.UtcNow,
                    IsVerified = false
                };
                _db.StudentProfiles.Add(profile);
                await _db.SaveChangesAsync();

                // Email delivery is best-effort; misconfigured SMTP must not block signup.
                await _emailService.SendWelcomeEmailAsync(user.Email!, user.FullName);

                await _signInManager.SignInAsync(user, isPersistent: false);
                return LocalRedirect(returnUrl ?? "/");
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user != null && user.IsActive)
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var callbackUrl = Url.Action(nameof(ResetPassword), "Account",
                    new { email = user.Email, code = token }, protocol: Request.Scheme);
                if (!string.IsNullOrEmpty(callbackUrl))
                {
                    await _emailService.SendAsync(
                        user.Email!,
                        "إعادة تعيين كلمة المرور",
                        $"<p>لإعادة تعيين كلمة المرور، اضغط على الرابط التالي:</p>" +
                        $"<p><a href=\"{WebUtility.HtmlEncode(callbackUrl)}\">إعادة تعيين كلمة المرور</a></p>" +
                        $"<p>ينتهي صلاحية الرابط خلال 3 ساعات. إذا لم تطلب هذا، تجاهل الرسالة.</p>");
                }
                _logger.LogInformation("Password reset requested for user {UserId}", user.Id);
            }

            // Always the same response so the endpoint cannot be used to enumerate accounts.
            TempData["Success"] = "إذا كان البريد مسجلاً لدينا، فستصلك رسالة إعادة التعيين";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string? email = null, string? code = null)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            {
                TempData["Error"] = "رابط إعادة التعيين غير صالح";
                return RedirectToAction(nameof(Login));
            }

            return View(new ResetPasswordViewModel { Email = email, Code = code });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null || !user.IsActive)
            {
                TempData["Error"] = "رابط إعادة التعيين غير صالح أو منتهي";
                return RedirectToAction(nameof(Login));
            }

            var result = await _userManager.ResetPasswordAsync(user, model.Code, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError("", error.Description);
                return View(model);
            }

            // Invalidate any cookies issued with the old password.
            await _userManager.UpdateSecurityStampAsync(user);
            TempData["Success"] = "تم تغيير كلمة المرور بنجاح. سجّل الدخول بكلمة المرور الجديدة";
            return RedirectToAction(nameof(Login));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            var model = new ProfileViewModel
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = user.PhoneNumber,
                AvatarUrl = user.AvatarUrl
            };

            ViewBag.Roles = await _userManager.GetRolesAsync(user);
            ViewBag.InstructorProfile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == user.Id);
            ViewBag.StudentProfile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == user.Id);
            ViewBag.SupervisorProfile = await _db.SupervisorProfiles.FirstOrDefaultAsync(p => p.UserId == user.Id);
            ViewBag.PageTitle = "الملف الشخصي";
            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            user.FirstName = model.FirstName;
            user.LastName = model.LastName;
            user.PhoneNumber = model.PhoneNumber;

            if (model.AvatarFile != null && model.AvatarFile.Length > 0)
            {
                var oldAvatar = user.AvatarUrl;
                user.AvatarUrl = await FileUploadHelper.UploadImage(model.AvatarFile, _env, "avatars");
                if (!string.IsNullOrEmpty(oldAvatar))
                    FileUploadHelper.DeleteFile(oldAvatar, _env);
            }

            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded)
            {
                TempData["Success"] = "تم تحديث الملف الشخصي بنجاح";
            }
            else
            {
                TempData["Error"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Profile));
        }

        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            // The change-password form lives on the Profile page; keep the route
            // working without pointing at a view that does not exist.
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = string.Join(" | ", ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .Where(m => !string.IsNullOrWhiteSpace(m)));
                return RedirectToAction(nameof(Profile));
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (result.Succeeded)
            {
                await _signInManager.RefreshSignInAsync(user);
                TempData["Success"] = "تم تغيير كلمة المرور بنجاح";
            }
            else
            {
                TempData["Error"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExternalLogin(string provider, string? returnUrl = null)
        {
            // Never challenge an arbitrary provider name supplied by the client.
            var schemes = await _signInManager.GetExternalAuthenticationSchemesAsync();
            if (string.IsNullOrWhiteSpace(provider) ||
                !schemes.Any(s => string.Equals(s.Name, provider, StringComparison.OrdinalIgnoreCase)))
            {
                TempData["Error"] = "مزود تسجيل الدخول غير مدعوم";
                return RedirectToAction(nameof(Login));
            }

            var redirectUrl = Url.Action("ExternalLoginCallback", "Account", new { ReturnUrl = returnUrl });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return Challenge(properties, provider);
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
        {
            if (remoteError != null)
            {
                ModelState.AddModelError("", $"خطأ من المزود الخارجي: {remoteError}");
                return View(nameof(Login));
            }

            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
                return RedirectToAction(nameof(Login));

            var schemes = await _signInManager.GetExternalAuthenticationSchemesAsync();
            if (!schemes.Any(s => string.Equals(s.Name, info.LoginProvider, StringComparison.OrdinalIgnoreCase)))
            {
                TempData["Error"] = "مزود تسجيل الدخول غير مدعوم";
                return RedirectToAction(nameof(Login));
            }

            // An external email is only trusted when the provider explicitly marks it verified.
            var verified = info.Principal.FindFirst("email_verified")?.Value
                ?? info.Principal.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailverified")?.Value;
            if (!string.Equals(verified, "true", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("", "لم يتم تأكيد بريدك الإلكتروني لدى المزود الخارجي");
                return View(nameof(Login));
            }

            var email = info.Principal.FindFirst(ClaimTypes.Email)?.Value;
            if (string.IsNullOrWhiteSpace(email))
            {
                ModelState.AddModelError("", "تعذر الحصول على البريد الإلكتروني من المزود الخارجي");
                return View(nameof(Login));
            }

            var signInResult = await _signInManager.ExternalLoginSignInAsync(
                info.LoginProvider, info.ProviderKey, isPersistent: false);

            if (signInResult.Succeeded)
            {
                var linked = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
                if (linked == null || !linked.IsActive)
                {
                    await _signInManager.SignOutAsync();
                    ModelState.AddModelError("", "الحساب غير نشط");
                    return View(nameof(Login));
                }
                return LocalRedirect(returnUrl ?? "/");
            }

            if (signInResult.IsLockedOut || signInResult.IsNotAllowed)
            {
                ModelState.AddModelError("", signInResult.IsLockedOut
                    ? "الحساب مقفل، حاول لاحقاً"
                    : "تسجيل الدخول غير مسموح لهذا الحساب");
                return View(nameof(Login));
            }

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                var name = info.Principal.FindFirst(ClaimTypes.Name)?.Value;
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    FirstName = name?.Split(' ').FirstOrDefault() ?? "User",
                    LastName = name?.Split(' ').Skip(1).FirstOrDefault() ?? "User",
                    EmailConfirmed = true,
                    IsActive = true
                };
                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    ModelState.AddModelError("", string.Join(" | ", createResult.Errors.Select(e => e.Description)));
                    return View(nameof(Login));
                }
                await _userManager.AddToRoleAsync(user, "Student");
            }

            if (!user.IsActive)
            {
                ModelState.AddModelError("", "الحساب غير نشط");
                return View(nameof(Login));
            }

            // AddLoginAsync fails when this provider/key is already linked to another account.
            var linkResult = await _userManager.AddLoginAsync(user, info);
            if (!linkResult.Succeeded)
            {
                ModelState.AddModelError("", string.Join(" | ", linkResult.Errors.Select(e => e.Description)));
                return View(nameof(Login));
            }

            await _signInManager.SignInAsync(user, isPersistent: false);
            return LocalRedirect(returnUrl ?? "/");
        }
    }
}