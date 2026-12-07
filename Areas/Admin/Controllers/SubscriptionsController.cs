using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SubscriptionsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public SubscriptionsController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var subscriptions = await _db.Subscriptions
                    .Include(s => s.Features)
                    .OrderBy(s => s.DisplayOrder)
                    .ToListAsync();
                return View(subscriptions);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل خطط الاشتراك: " + ex.Message;
                return View(new List<Subscription>());
            }
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Subscription model)
        {
            try
            {
                if (!ModelState.IsValid) return View(model);

                model.CreatedAt = DateTime.UtcNow;
                _db.Subscriptions.Add(model);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إضافة خطة الاشتراك بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إضافة الخطة: " + ex.Message;
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                var subscription = await _db.Subscriptions
                    .Include(s => s.Features)
                    .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted);

                if (subscription == null)
                {
                    TempData["Error"] = "خطة الاشتراك غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                return View(subscription);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Subscription model)
        {
            try
            {
                if (!ModelState.IsValid) return View(model);

                var subscription = await _db.Subscriptions.FirstOrDefaultAsync(s => s.Id == model.Id && !s.IsDeleted);
                if (subscription == null)
                {
                    TempData["Error"] = "خطة الاشتراك غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                subscription.Name = model.Name;
                subscription.NameEn = model.NameEn;
                subscription.Description = model.Description;
                subscription.MonthlyPrice = model.MonthlyPrice;
                subscription.YearlyPrice = model.YearlyPrice;
                subscription.DurationDays = model.DurationDays;
                subscription.Type = model.Type;
                subscription.MaxCourses = model.MaxCourses;
                subscription.IncludesLiveSessions = model.IncludesLiveSessions;
                subscription.IncludesCertificates = model.IncludesCertificates;
                subscription.IncludesDownloads = model.IncludesDownloads;
                subscription.PrioritySupport = model.PrioritySupport;
                subscription.IsActive = model.IsActive;
                subscription.DisplayOrder = model.DisplayOrder;
                subscription.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث خطة الاشتراك بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحديث الخطة: " + ex.Message;
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var subscription = await _db.Subscriptions
                    .Include(s => s.UserSubscriptions)
                    .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted);

                if (subscription == null)
                {
                    TempData["Error"] = "خطة الاشتراك غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                if (subscription.UserSubscriptions.Any(us => us.IsActive))
                {
                    TempData["Error"] = "لا يمكن حذف الخطة لأنها تحتوي على مشتركين نشطين";
                    return RedirectToAction(nameof(Index));
                }

                subscription.IsDeleted = true;
                subscription.DeletedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم حذف خطة الاشتراك بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء حذف الخطة: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpGet]
        public async Task<IActionResult> Features(int id)
        {
            try
            {
                var subscription = await _db.Subscriptions
                    .Include(s => s.Features.OrderBy(f => f.DisplayOrder))
                    .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted);

                if (subscription == null)
                {
                    TempData["Error"] = "خطة الاشتراك غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                return View(subscription);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddFeature(int subscriptionId, SubscriptionFeature feature)
        {
            try
            {
                var subscription = await _db.Subscriptions.FirstOrDefaultAsync(s => s.Id == subscriptionId && !s.IsDeleted);
                if (subscription == null)
                {
                    TempData["Error"] = "خطة الاشتراك غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                feature.SubscriptionId = subscriptionId;
                feature.CreatedAt = DateTime.UtcNow;
                _db.SubscriptionFeatures.Add(feature);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إضافة الميزة بنجاح";
                return RedirectToAction(nameof(Features), new { id = subscriptionId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إضافة الميزة: " + ex.Message;
                return RedirectToAction(nameof(Features), new { id = subscriptionId });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveFeature(int id, int subscriptionId)
        {
            try
            {
                var feature = await _db.SubscriptionFeatures.FirstOrDefaultAsync(f => f.Id == id && f.SubscriptionId == subscriptionId);
                if (feature == null)
                {
                    TempData["Error"] = "الميزة غير موجودة";
                    return RedirectToAction(nameof(Features), new { id = subscriptionId });
                }

                _db.SubscriptionFeatures.Remove(feature);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم حذف الميزة بنجاح";
                return RedirectToAction(nameof(Features), new { id = subscriptionId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء حذف الميزة: " + ex.Message;
                return RedirectToAction(nameof(Features), new { id = subscriptionId });
            }
        }
    }
}
