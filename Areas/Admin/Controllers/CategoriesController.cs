using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class CategoriesController : Controller
    {
        private readonly ApplicationDbContext _db;

        public CategoriesController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var categories = await _db.Categories
                    .Include(c => c.SubCategories)
                    .Where(c => !c.IsDeleted)
                    .OrderBy(c => c.DisplayOrder)
                    .ToListAsync();

                return View(categories);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل التصنيفات: " + ex.Message;
                return View(new List<Category>());
            }
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.ParentCategories = await _db.Categories
                .Where(c => !c.IsDeleted && c.ParentCategoryId == null)
                .OrderBy(c => c.DisplayOrder)
                .ToListAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Category model)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    ViewBag.ParentCategories = await _db.Categories
                        .Where(c => !c.IsDeleted && c.ParentCategoryId == null)
                        .OrderBy(c => c.DisplayOrder)
                        .ToListAsync();
                    return View(model);
                }

                model.CreatedAt = DateTime.UtcNow;
                model.IsDeleted = false;
                model.IsActive = true;

                _db.Categories.Add(model);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إضافة التصنيف بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إضافة التصنيف: " + ex.Message;
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
                if (category == null)
                {
                    TempData["Error"] = "التصنيف غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                ViewBag.ParentCategories = await _db.Categories
                    .Where(c => !c.IsDeleted && c.ParentCategoryId == null && c.Id != id)
                    .OrderBy(c => c.DisplayOrder)
                    .ToListAsync();

                return View(category);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Category model)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    ViewBag.ParentCategories = await _db.Categories
                        .Where(c => !c.IsDeleted && c.ParentCategoryId == null && c.Id != model.Id)
                        .OrderBy(c => c.DisplayOrder)
                        .ToListAsync();
                    return View(model);
                }

                var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == model.Id && !c.IsDeleted);
                if (category == null)
                {
                    TempData["Error"] = "التصنيف غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                category.Name = model.Name;
                category.NameEn = model.NameEn;
                category.Description = model.Description;
                category.ImageUrl = model.ImageUrl;
                category.Icon = model.Icon;
                category.ParentCategoryId = model.ParentCategoryId;
                category.DisplayOrder = model.DisplayOrder;
                category.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث التصنيف بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحديث التصنيف: " + ex.Message;
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var category = await _db.Categories
                    .Include(c => c.SubCategories)
                    .Include(c => c.Courses)
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

                if (category == null)
                {
                    TempData["Error"] = "التصنيف غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                if (category.Courses.Any(c => !c.IsDeleted))
                {
                    TempData["Error"] = "لا يمكن حذف التصنيف لأنه يحتوي على دورات";
                    return RedirectToAction(nameof(Index));
                }

                category.IsDeleted = true;
                category.DeletedAt = DateTime.UtcNow;

                foreach (var sub in category.SubCategories.Where(s => !s.IsDeleted))
                {
                    sub.IsDeleted = true;
                    sub.DeletedAt = DateTime.UtcNow;
                }

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم حذف التصنيف بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء حذف التصنيف: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            try
            {
                var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
                if (category == null)
                {
                    TempData["Error"] = "التصنيف غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                category.IsActive = !category.IsActive;
                category.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                var status = category.IsActive ? "تفعيل" : "إلغاء تفعيل";
                TempData["Success"] = $"تم {status} التصنيف بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }
    }
}
