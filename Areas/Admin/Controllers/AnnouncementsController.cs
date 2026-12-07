using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class AnnouncementsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AnnouncementsController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var announcements = await _db.Announcements
                    .Include(a => a.Course)
                    .Include(a => a.Author)
                    .Where(a => !a.IsDeleted)
                    .OrderByDescending(a => a.CreatedAt)
                    .ToListAsync();

                return View(announcements);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل الإعلانات: " + ex.Message;
                return View(new List<Announcement>());
            }
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Courses = await _db.Courses
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Announcement model)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    ViewBag.Courses = await _db.Courses
                        .Where(c => !c.IsDeleted)
                        .OrderByDescending(c => c.CreatedAt)
                        .ToListAsync();
                    return View(model);
                }

                var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name);

                var announcement = new Announcement
                {
                    Title = model.Title,
                    Content = model.Content,
                    CourseId = model.CourseId,
                    AuthorId = user?.Id,
                    Type = model.Type,
                    Priority = model.Priority,
                    PublishAt = model.PublishAt,
                    ExpireAt = model.ExpireAt,
                    IsPublished = model.IsPublished,
                    SendNotification = model.SendNotification,
                    SendEmail = model.SendEmail,
                    ImageUrl = model.ImageUrl,
                    CreatedAt = DateTime.UtcNow
                };

                _db.Announcements.Add(announcement);
                await _db.SaveChangesAsync();

                if (announcement.SendNotification && announcement.IsPublished)
                {
                    await SendAnnouncementNotifications(announcement);
                }

                TempData["Success"] = "تم إنشاء الإعلان بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إنشاء الإعلان: " + ex.Message;
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                var announcement = await _db.Announcements
                    .Include(a => a.Course)
                    .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted);

                if (announcement == null)
                {
                    TempData["Error"] = "الإعلان غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                ViewBag.Courses = await _db.Courses
                    .Where(c => !c.IsDeleted)
                    .OrderByDescending(c => c.CreatedAt)
                    .ToListAsync();

                return View(announcement);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Announcement model)
        {
            try
            {
                if (!ModelState.IsValid) return View(model);

                var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == model.Id && !a.IsDeleted);
                if (announcement == null)
                {
                    TempData["Error"] = "الإعلان غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                announcement.Title = model.Title;
                announcement.Content = model.Content;
                announcement.CourseId = model.CourseId;
                announcement.Type = model.Type;
                announcement.Priority = model.Priority;
                announcement.PublishAt = model.PublishAt;
                announcement.ExpireAt = model.ExpireAt;
                announcement.IsPublished = model.IsPublished;
                announcement.SendNotification = model.SendNotification;
                announcement.SendEmail = model.SendEmail;
                announcement.ImageUrl = model.ImageUrl;
                announcement.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث الإعلان بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحديث الإعلان: " + ex.Message;
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted);
                if (announcement == null)
                {
                    TempData["Error"] = "الإعلان غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                announcement.IsDeleted = true;
                announcement.DeletedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم حذف الإعلان بنجاح";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء حذف الإعلان: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        private async Task SendAnnouncementNotifications(Announcement announcement)
        {
            try
            {
                if (announcement.CourseId.HasValue)
                {
                    var enrollments = await _db.Enrollments
                        .Where(e => e.CourseId == announcement.CourseId.Value && e.Status == EnrollmentStatus.Active)
                        .ToListAsync();

                    foreach (var enrollment in enrollments)
                    {
                        var notification = new Notification
                        {
                            UserId = enrollment.StudentId,
                            Title = announcement.Title,
                            Message = announcement.Content,
                            Type = NotificationType.Announcement,
                            Priority = (NotificationPriority)(int)announcement.Priority,
                            ReferenceId = announcement.Id.ToString(),
                            ReferenceType = "Announcement",
                            IsSent = true,
                            SentAt = DateTime.UtcNow,
                            CreatedAt = DateTime.UtcNow
                        };
                        _db.Notifications.Add(notification);
                    }
                }

                await _db.SaveChangesAsync();
            }
            catch
            {
            }
        }
    }
}
