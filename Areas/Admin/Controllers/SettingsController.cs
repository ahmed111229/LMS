using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using LMS.Services;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SettingsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<SettingsController> _logger;
        private readonly ISecretProtector _secrets;
        private readonly IAuditLogger _audit;

        public SettingsController(
            ApplicationDbContext db,
            IWebHostEnvironment env,
            ILogger<SettingsController> logger,
            ISecretProtector secrets,
            IAuditLogger audit)
        {
            _db = db;
            _env = env;
            _logger = logger;
            _secrets = secrets;
            _audit = audit;
        }

        public IActionResult Index()
        {
            return View();
        }

        public async Task<IActionResult> General()
        {
            var settings = await _db.SiteSettings.FirstOrDefaultAsync() ?? new SiteSettings();
            return View(settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> General(SiteSettings model, IFormFile? LogoFile, IFormFile? FaviconFile)
        {
            try
            {
                var settings = await _db.SiteSettings.FirstOrDefaultAsync();
                if (settings == null)
                {
                    settings = new SiteSettings { CreatedAt = DateTime.UtcNow };
                    _db.SiteSettings.Add(settings);
                }

                settings.SiteNameAr = model.SiteNameAr ?? string.Empty;
                settings.SiteNameEn = model.SiteNameEn;
                settings.SiteDescription = model.SiteDescription;
                settings.ContactEmail = model.ContactEmail;
                settings.ContactPhone = model.ContactPhone;
                settings.Address = model.Address;
                settings.FacebookUrl = model.FacebookUrl;
                settings.TwitterUrl = model.TwitterUrl;
                settings.LinkedInUrl = model.LinkedInUrl;
                settings.IsRegistrationOpen = model.IsRegistrationOpen;
                settings.IsMaintenanceMode = model.IsMaintenanceMode;
                settings.UpdatedAt = DateTime.UtcNow;

                if (LogoFile != null && LogoFile.Length > 0)
                {
                    var oldLogo = settings.LogoUrl;
                    settings.LogoUrl = await FileUploadHelper.UploadImage(LogoFile, _env, "settings");
                    if (!string.IsNullOrEmpty(oldLogo)) FileUploadHelper.DeleteFile(oldLogo, _env);
                }

                if (FaviconFile != null && FaviconFile.Length > 0)
                {
                    var oldFavicon = settings.FaviconUrl;
                    settings.FaviconUrl = await FileUploadHelper.UploadImage(FaviconFile, _env, "settings");
                    if (!string.IsNullOrEmpty(oldFavicon)) FileUploadHelper.DeleteFile(oldFavicon, _env);
                }

                await _db.SaveChangesAsync();

                _logger.LogInformation("General settings updated by admin");
                _audit.Log("Settings.GeneralUpdated", "SiteSettings");
                TempData["Success"] = "تم حفظ الإعدادات العامة بنجاح";
                return RedirectToAction(nameof(General));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating general settings");
                TempData["Error"] = "حدث خطأ أثناء حفظ الإعدادات العامة: " + ex.Message;
                return View(model);
            }
        }

        public async Task<IActionResult> Payment()
        {
            var settings = await _db.PaymentSettings.AsNoTracking().FirstOrDefaultAsync() ?? new PaymentSettings();

            // Never render stored ciphertext to the page; the password inputs intentionally
            // stay blank so blank means "keep the existing value".
            settings.FawrySecurityKey = _secrets.Unprotect(settings.FawrySecurityKey);
            settings.PaymobApiKey = _secrets.Unprotect(settings.PaymobApiKey);
            settings.StripeSecretKey = _secrets.Unprotect(settings.StripeSecretKey);

            return View(settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Payment(PaymentSettings model)
        {
            try
            {
                var settings = await _db.PaymentSettings.FirstOrDefaultAsync();
                if (settings == null)
                {
                    settings = new PaymentSettings { CreatedAt = DateTime.UtcNow };
                    _db.PaymentSettings.Add(settings);
                }

                // The page has two separate forms posting to this action, so only
                // update the fields that were actually submitted on this request.
                if (Request.HasFormContentType)
                {
                    var form = Request.Form;
                    if (form.ContainsKey(nameof(model.InstapayAccount))) settings.InstapayAccount = model.InstapayAccount;
                    if (form.ContainsKey(nameof(model.InstapayAccountName))) settings.InstapayAccountName = model.InstapayAccountName;
                    if (form.ContainsKey(nameof(model.VodafoneCashPhone))) settings.VodafoneCashPhone = model.VodafoneCashPhone;
                    if (form.ContainsKey(nameof(model.FawryMerchantCode))) settings.FawryMerchantCode = model.FawryMerchantCode;
                    if (form.ContainsKey(nameof(model.FawrySecurityKey)) && !string.IsNullOrEmpty(model.FawrySecurityKey))
                        settings.FawrySecurityKey = _secrets.Protect(model.FawrySecurityKey);
                    if (form.ContainsKey(nameof(model.PaymobApiKey)) && !string.IsNullOrEmpty(model.PaymobApiKey))
                        settings.PaymobApiKey = _secrets.Protect(model.PaymobApiKey);
                    if (form.ContainsKey(nameof(model.PaymobIframeId))) settings.PaymobIframeId = model.PaymobIframeId;
                    if (form.ContainsKey(nameof(model.StripePublishableKey))) settings.StripePublishableKey = model.StripePublishableKey;
                    if (form.ContainsKey(nameof(model.StripeSecretKey)) && !string.IsNullOrEmpty(model.StripeSecretKey))
                        settings.StripeSecretKey = _secrets.Protect(model.StripeSecretKey);
                    if (form.ContainsKey(nameof(model.PlatformFee))) settings.PlatformFee = model.PlatformFee;
                    if (form.ContainsKey(nameof(model.MinWithdrawal))) settings.MinWithdrawal = model.MinWithdrawal;
                }

                settings.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                _logger.LogInformation("Payment settings updated by admin");
                _audit.Log("Settings.PaymentUpdated", "PaymentSettings");
                TempData["Success"] = "تم حفظ إعدادات الدفع بنجاح";
                return RedirectToAction(nameof(Payment));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating payment settings");
                TempData["Error"] = "حدث خطأ أثناء حفظ إعدادات الدفع: " + ex.Message;
                return View(model);
            }
        }

        public async Task<IActionResult> Email()
        {
            var settings = await _db.EmailSettings.AsNoTracking().FirstOrDefaultAsync() ?? new EmailSettings();
            settings.SmtpPassword = _secrets.Unprotect(settings.SmtpPassword);
            return View(settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Email(EmailSettings model)
        {
            try
            {
                var settings = await _db.EmailSettings.FirstOrDefaultAsync();
                if (settings == null)
                {
                    settings = new EmailSettings { CreatedAt = DateTime.UtcNow };
                    _db.EmailSettings.Add(settings);
                }

                settings.SmtpHost = model.SmtpHost;
                settings.SmtpPort = model.SmtpPort;
                settings.SmtpEmail = model.SmtpEmail;
                if (!string.IsNullOrEmpty(model.SmtpPassword))
                    settings.SmtpPassword = _secrets.Protect(model.SmtpPassword);
                settings.UseSsl = model.UseSsl;
                settings.UseDefaultCredentials = model.UseDefaultCredentials;
                settings.SendWelcomeEmail = model.SendWelcomeEmail;
                settings.SendEnrollmentEmail = model.SendEnrollmentEmail;
                settings.SendCertificateEmail = model.SendCertificateEmail;
                settings.SendPaymentEmail = model.SendPaymentEmail;
                settings.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                _logger.LogInformation("Email settings updated by admin");
                _audit.Log("Settings.EmailUpdated", "EmailSettings");
                TempData["Success"] = "تم حفظ إعدادات البريد الإلكتروني بنجاح";
                return RedirectToAction(nameof(Email));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating email settings");
                TempData["Error"] = "حدث خطأ أثناء حفظ إعدادات البريد: " + ex.Message;
                return View(model);
            }
        }

        public async Task<IActionResult> Localization()
        {
            var settings = await _db.LocalizationSettings.FirstOrDefaultAsync() ?? new LocalizationSettings();
            return View(settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Localization(LocalizationSettings model)
        {
            try
            {
                var settings = await _db.LocalizationSettings.FirstOrDefaultAsync();
                if (settings == null)
                {
                    settings = new LocalizationSettings { CreatedAt = DateTime.UtcNow };
                    _db.LocalizationSettings.Add(settings);
                }

                settings.DefaultLanguage = model.DefaultLanguage;
                settings.Timezone = model.Timezone;
                settings.Direction = model.Direction;
                settings.DateFormat = model.DateFormat;
                settings.TimeFormat = model.TimeFormat;
                settings.Currency = model.Currency;
                settings.EnableMultiLanguage = model.EnableMultiLanguage;
                settings.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                _logger.LogInformation("Localization settings updated by admin");
                TempData["Success"] = "تم حفظ إعدادات اللغة والمنطقة بنجاح";
                return RedirectToAction(nameof(Localization));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating localization settings");
                TempData["Error"] = "حدث خطأ أثناء حفظ إعدادات اللغة والمنطقة: " + ex.Message;
                return View(model);
            }
        }
    }
}