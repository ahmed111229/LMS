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
    public class CoursesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public CoursesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(string? search, int? categoryId, string? status, int page = 1)
        {
            const int pageSize = 15;

            var query = _db.Courses
                .Include(c => c.Category)
                .Include(c => c.Instructor).ThenInclude(i => i!.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(c => c.Title.Contains(search) || c.Code!.Contains(search) || c.Description.Contains(search));

            if (categoryId.HasValue && categoryId.Value > 0)
                query = query.Where(c => c.CategoryId == categoryId.Value);

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CourseStatus>(status, out var courseStatus))
                query = query.Where(c => c.Status == courseStatus);

            var total = await query.CountAsync();
            var courses = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new
                {
                    c.Id,
                    c.Title,
                    c.Code,
                    c.Price,
                    c.DiscountPrice,
                    c.Status,
                    c.Level,
                    c.Type,
                    c.IsFeatured,
                    c.IsDeleted,
                    c.CreatedAt,
                    c.PublishedAt,
                    CategoryName = c.Category!.Name,
                    InstructorName = c.Instructor!.User!.FirstName + " " + c.Instructor!.User!.LastName,
                    EnrollmentsCount = c.Enrollments.Count,
                    ReviewsCount = c.Reviews.Count,
                    AverageRating = c.Reviews.Where(r => r.IsApproved).Average(r => (double?)r.Rating) ?? 0,
                    ModulesCount = c.Modules.Count,
                    LessonsCount = c.Modules.SelectMany(m => m.Lessons).Count()
                })
                .ToListAsync();

            ViewBag.Courses = courses;
            ViewBag.Search = search;
            ViewBag.CategoryId = categoryId;
            ViewBag.StatusFilter = status;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.Categories = new SelectList(await _db.Categories.Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync(), "Id", "Name", categoryId);
            ViewBag.PageTitle = "إدارة الدورات";
            return View();
        }

        public async Task<IActionResult> Details(int id)
        {
            var course = await _db.Courses
                .Include(c => c.Category)
                .Include(c => c.Instructor).ThenInclude(i => i!.User)
                .Include(c => c.Modules.OrderBy(m => m.Order)).ThenInclude(m => m.Lessons.OrderBy(l => l.Order))
                .Include(c => c.Modules).ThenInclude(m => m.Lessons).ThenInclude(l => l.Materials)
                .Include(c => c.Materials)
                .Include(c => c.Enrollments).ThenInclude(e => e.Student)
                .Include(c => c.Reviews).ThenInclude(r => r.Student)
                .Include(c => c.LiveSessions)
                .Include(c => c.Exams)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Course = course;
            ViewBag.PageTitle = $"تفاصيل الدورة: {course.Title}";
            return View();
        }

        public async Task<IActionResult> Create()
        {
            ViewBag.Categories = new SelectList(await _db.Categories.Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
            var instructors = await _db.InstructorProfiles
                .Where(i => i.IsVerified)
                .Include(i => i.User)
                .Select(i => new { i.Id, FullName = i.User.FirstName + " " + i.User.LastName, i.PayType, i.PayRate })
                .ToListAsync();
            ViewBag.Instructors = new SelectList(instructors, "Id", "FullName");
            ViewBag.InstructorPayData = instructors.ToDictionary(i => i.Id, i => new { PayType = (int)i.PayType, PayRate = i.PayRate });
            ViewBag.Levels = new SelectList(Enum.GetValues<CourseLevel>().Select(e => new { Value = (int)e, Text = GetLevelText(e) }), "Value", "Text");
            ViewBag.Types = new SelectList(Enum.GetValues<CourseType>().Select(e => new { Value = (int)e, Text = GetTypeText(e) }), "Value", "Text");
            ViewBag.Statuses = new SelectList(Enum.GetValues<CourseStatus>().Select(e => new { Value = (int)e, Text = GetStatusText(e) }), "Value", "Text");
            ViewBag.PageTitle = "إضافة دورة جديدة";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Course model, int? instructorPayType, decimal? instructorPayRate)
        {
            ModelState.Remove("instructorPayType");
            ModelState.Remove("instructorPayRate");
            if (!ModelState.IsValid)
            {
                ViewBag.Categories = new SelectList(await _db.Categories.Where(c => c.IsActive).ToListAsync(), "Id", "Name", model.CategoryId);
                var instructors = await _db.InstructorProfiles
                    .Where(i => i.IsVerified)
                    .Include(i => i.User)
                    .Select(i => new { i.Id, FullName = i.User.FirstName + " " + i.User.LastName, i.PayType, i.PayRate })
                    .ToListAsync();
                ViewBag.Instructors = new SelectList(instructors, "Id", "FullName", model.InstructorId);
                ViewBag.InstructorPayData = instructors.ToDictionary(i => i.Id, i => new { PayType = (int)i.PayType, PayRate = i.PayRate });
                ViewBag.Levels = new SelectList(Enum.GetValues<CourseLevel>().Select(e => new { Value = (int)e, Text = GetLevelText(e) }), "Value", "Text", (int)model.Level);
                ViewBag.Types = new SelectList(Enum.GetValues<CourseType>().Select(e => new { Value = (int)e, Text = GetTypeText(e) }), "Value", "Text", (int)model.Type);
                ViewBag.Statuses = new SelectList(Enum.GetValues<CourseStatus>().Select(e => new { Value = (int)e, Text = GetStatusText(e) }), "Value", "Text", (int)model.Status);
                return View(model);
            }

            try
            {
                var userId = int.Parse(_userManager.GetUserId(User)!);
                model.CreatedByUserId = userId;
                model.CreatedAt = DateTime.UtcNow;

                if (model.InstructorId > 0 && instructorPayType.HasValue && instructorPayRate.HasValue)
                {
                    var instructorProfile = await _db.InstructorProfiles.FindAsync(model.InstructorId);
                    if (instructorProfile != null)
                    {
                        instructorProfile.PayType = (InstructorPayType)instructorPayType.Value;
                        instructorProfile.PayRate = instructorPayRate.Value;
                        instructorProfile.UpdatedAt = DateTime.UtcNow;
                    }
                }

                // Handle schedule data
                var scheduleDays = Request.Form["ScheduleDays"];
                var scheduleStartTime = Request.Form["ScheduleStartTime"];
                var scheduleEndTime = Request.Form["ScheduleEndTime"];
                var scheduleLocation = Request.Form["ScheduleLocation"];
                var scheduleMeetingUrl = Request.Form["ScheduleMeetingUrl"];

                if (!string.IsNullOrEmpty(scheduleStartTime) && !string.IsNullOrEmpty(scheduleEndTime) && scheduleDays.Count > 0)
                {
                    if (TimeSpan.TryParse(scheduleStartTime, out var startTime) && TimeSpan.TryParse(scheduleEndTime, out var endTime))
                    {
                        foreach (var dayStr in scheduleDays)
                        {
                            if (Enum.TryParse<DayOfWeek>(dayStr, out var dayOfWeek))
                            {
                                var schedule = new CourseSchedule
                                {
                                    CourseId = model.Id,
                                    DayOfWeek = dayOfWeek,
                                    StartTime = startTime,
                                    EndTime = endTime,
                                    Location = scheduleLocation,
                                    MeetingUrl = scheduleMeetingUrl,
                                    IsRecurring = true,
                                    CreatedAt = DateTime.UtcNow
                                };
                                model.Schedules.Add(schedule);
                            }
                        }
                    }
                }

                _db.Courses.Add(model);
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إنشاء الدورة بنجاح";
                return RedirectToAction(nameof(Details), new { id = model.Id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء إنشاء الدورة: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        public async Task<IActionResult> Edit(int id)
        {
            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Categories = new SelectList(await _db.Categories.Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync(), "Id", "Name", course.CategoryId);
            var instructors = await _db.InstructorProfiles
                .Where(i => i.IsVerified)
                .Include(i => i.User)
                .Select(i => new { i.Id, FullName = i.User.FirstName + " " + i.User.LastName, i.PayType, i.PayRate })
                .ToListAsync();
            ViewBag.Instructors = new SelectList(instructors, "Id", "FullName", course.InstructorId);
            ViewBag.InstructorPayData = instructors.ToDictionary(i => i.Id, i => new { PayType = (int)i.PayType, PayRate = i.PayRate });
            ViewBag.Levels = new SelectList(Enum.GetValues<CourseLevel>().Select(e => new { Value = (int)e, Text = GetLevelText(e) }), "Value", "Text", (int)course.Level);
            ViewBag.Types = new SelectList(Enum.GetValues<CourseType>().Select(e => new { Value = (int)e, Text = GetTypeText(e) }), "Value", "Text", (int)course.Type);
            ViewBag.Statuses = new SelectList(Enum.GetValues<CourseStatus>().Select(e => new { Value = (int)e, Text = GetStatusText(e) }), "Value", "Text", (int)course.Status);
            ViewBag.PageTitle = $"تعديل الدورة: {course.Title}";
            return View(course);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Course model, int? instructorPayType, decimal? instructorPayRate)
        {
            if (id != model.Id)
            {
                TempData["Error"] = "معرف الدورة غير متطابق";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Categories = new SelectList(await _db.Categories.Where(c => c.IsActive).ToListAsync(), "Id", "Name", model.CategoryId);
                var instructors = await _db.InstructorProfiles
                    .Where(i => i.IsVerified)
                    .Include(i => i.User)
                    .Select(i => new { i.Id, FullName = i.User.FirstName + " " + i.User.LastName })
                    .ToListAsync();
                ViewBag.Instructors = new SelectList(instructors, "Id", "FullName", model.InstructorId);
                ViewBag.Levels = new SelectList(Enum.GetValues<CourseLevel>().Select(e => new { Value = (int)e, Text = GetLevelText(e) }), "Value", "Text", (int)model.Level);
                ViewBag.Types = new SelectList(Enum.GetValues<CourseType>().Select(e => new { Value = (int)e, Text = GetTypeText(e) }), "Value", "Text", (int)model.Type);
                ViewBag.Statuses = new SelectList(Enum.GetValues<CourseStatus>().Select(e => new { Value = (int)e, Text = GetStatusText(e) }), "Value", "Text", (int)model.Status);
                return View(model);
            }

            try
            {
                var existing = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
                if (existing == null)
                {
                    TempData["Error"] = "الدورة غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                if (model.InstructorId > 0 && instructorPayType.HasValue && instructorPayRate.HasValue)
                {
                    var instructorProfile = await _db.InstructorProfiles.FindAsync(model.InstructorId);
                    if (instructorProfile != null)
                    {
                        instructorProfile.PayType = (InstructorPayType)instructorPayType.Value;
                        instructorProfile.PayRate = instructorPayRate.Value;
                        instructorProfile.UpdatedAt = DateTime.UtcNow;
                    }
                }

                // Handle schedule data for Edit
                var scheduleDays = Request.Form["ScheduleDays"];
                var scheduleStartTime = Request.Form["ScheduleStartTime"];
                var scheduleEndTime = Request.Form["ScheduleEndTime"];
                var scheduleLocation = Request.Form["ScheduleLocation"];
                var scheduleMeetingUrl = Request.Form["ScheduleMeetingUrl"];

                // Remove existing schedules if new ones provided
                if (!string.IsNullOrEmpty(scheduleStartTime) && !string.IsNullOrEmpty(scheduleEndTime) && scheduleDays.Count > 0)
                {
                    if (TimeSpan.TryParse(scheduleStartTime, out var startTime) && TimeSpan.TryParse(scheduleEndTime, out var endTime))
                    {
                        // Remove existing schedules for this course
                        var existingSchedules = await _db.CourseSchedules.Where(s => s.CourseId == existing.Id).ToListAsync();
                        _db.CourseSchedules.RemoveRange(existingSchedules);

                        foreach (var dayStr in scheduleDays)
                        {
                            if (Enum.TryParse<DayOfWeek>(dayStr, out var dayOfWeek))
                            {
                                var schedule = new CourseSchedule
                                {
                                    CourseId = existing.Id,
                                    DayOfWeek = dayOfWeek,
                                    StartTime = startTime,
                                    EndTime = endTime,
                                    Location = scheduleLocation,
                                    MeetingUrl = scheduleMeetingUrl,
                                    IsRecurring = true,
                                    CreatedAt = DateTime.UtcNow
                                };
                                _db.CourseSchedules.Add(schedule);
                            }
                        }
                    }
                }

                existing.Title = model.Title;
                existing.TitleEn = model.TitleEn;
                existing.Code = model.Code;
                existing.Description = model.Description;
                existing.DescriptionEn = model.DescriptionEn;
                existing.CategoryId = model.CategoryId;
                existing.InstructorId = model.InstructorId;
                existing.Price = model.Price;
                existing.DiscountPrice = model.DiscountPrice;
                existing.DiscountStartDate = model.DiscountStartDate;
                existing.DiscountEndDate = model.DiscountEndDate;
                existing.Level = model.Level;
                existing.Type = model.Type;
                existing.Status = model.Status;
                existing.DurationHours = model.DurationHours;
                existing.MaxStudents = model.MaxStudents;
                existing.HasCertificate = model.HasCertificate;
                existing.IsFeatured = model.IsFeatured;
                existing.ThumbnailUrl = model.ThumbnailUrl;
                existing.PreviewVideoUrl = model.PreviewVideoUrl;
                existing.Requirements = model.Requirements;
                existing.LearningOutcomes = model.LearningOutcomes;
                existing.TargetAudience = model.TargetAudience;
                existing.StartDate = model.StartDate;
                existing.EndDate = model.EndDate;
                existing.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث الدورة بنجاح";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تحديث الدورة: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                course.IsDeleted = true;
                course.DeletedAt = DateTime.UtcNow;
                course.Status = CourseStatus.Archived;
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم أرشفة الدورة بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء حذف الدورة: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Publish(int id)
        {
            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            course.Status = CourseStatus.Published;
            course.PublishedAt = DateTime.UtcNow;
            course.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم نشر الدورة بنجاح";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archive(int id)
        {
            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            course.Status = CourseStatus.Archived;
            course.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم أرشفة الدورة بنجاح";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleFeatured(int id)
        {
            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                return Json(new { success = false, message = "الدورة غير موجودة" });
            }

            course.IsFeatured = !course.IsFeatured;
            course.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            return Json(new { success = true, isFeatured = course.IsFeatured, message = course.IsFeatured ? "تم التحديد كمميز" : "تم إلغاء التميز" });
        }

        [HttpGet]
        public async Task<IActionResult> Filter(string? search, int? categoryId, string? status)
        {
            var query = _db.Courses
                .Include(c => c.Category)
                .Include(c => c.Instructor).ThenInclude(i => i!.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(c => c.Title.Contains(search) || c.Code!.Contains(search));

            if (categoryId.HasValue && categoryId.Value > 0)
                query = query.Where(c => c.CategoryId == categoryId.Value);

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CourseStatus>(status, out var courseStatus))
                query = query.Where(c => c.Status == courseStatus);

            var courses = await query
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new
                {
                    c.Id,
                    c.Title,
                    c.Code,
                    c.Price,
                    c.DiscountPrice,
                    c.Status,
                    c.Level,
                    c.IsFeatured,
                    c.CreatedAt,
                    c.PublishedAt,
                    CategoryName = c.Category!.Name,
                    InstructorName = c.Instructor!.User!.FirstName + " " + c.Instructor!.User!.LastName,
                    EnrollmentsCount = c.Enrollments.Count,
                    ReviewsCount = c.Reviews.Count,
                    AverageRating = c.Reviews.Where(r => r.IsApproved).Average(r => (double?)r.Rating) ?? 0
                })
                .ToListAsync();

            return Json(courses);
        }

        public async Task<IActionResult> ManageStudents(int id)
        {
            var course = await _db.Courses
                .Include(c => c.Instructor).ThenInclude(i => i!.User)
                .FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            var enrolledIds = await _db.Enrollments
                .Where(e => e.CourseId == id)
                .Select(e => e.StudentId)
                .ToListAsync();

            var allStudents = await _db.StudentProfiles
                .Include(s => s.User)
                .ToListAsync();

            var availableStudents = allStudents
                .Where(s => !enrolledIds.Contains(s.UserId))
                .ToList();

            var enrolledStudents = allStudents
                .Where(s => enrolledIds.Contains(s.UserId))
                .ToList();

            ViewBag.Course = course;
            ViewBag.AvailableStudents = availableStudents;
            ViewBag.EnrolledStudents = enrolledStudents;
            ViewBag.PageTitle = $"إدارة طلاب: {course.Title}";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddStudent(int courseId, int studentId)
        {
            try
            {
                var existing = await _db.Enrollments
                    .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);
                if (existing)
                {
                    TempData["Error"] = "الطالب مسجل بالفعل في هذه الدورة";
                    return RedirectToAction(nameof(ManageStudents), new { id = courseId });
                }

                _db.Enrollments.Add(new Enrollment
                {
                    StudentId = studentId,
                    CourseId = courseId,
                    Status = EnrollmentStatus.Active,
                    Source = EnrollmentSource.Admin,
                    TotalAmount = 0,
                    PaidAmount = 0,
                    EnrolledAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إضافة الطالب بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }
            return RedirectToAction(nameof(ManageStudents), new { id = courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveStudent(int courseId, int studentId)
        {
            try
            {
                var enrollment = await _db.Enrollments
                    .FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == courseId);
                if (enrollment != null)
                {
                    _db.Enrollments.Remove(enrollment);
                    await _db.SaveChangesAsync();
                    TempData["Success"] = "تم إزالة الطالب من الدورة";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }
            return RedirectToAction(nameof(ManageStudents), new { id = courseId });
        }

        private static string GetLevelText(CourseLevel level) => level switch
        {
            CourseLevel.Beginner => "مبتدئ",
            CourseLevel.Intermediate => "متوسط",
            CourseLevel.Advanced => "متقدم",
            CourseLevel.Expert => "خبير",
            _ => level.ToString()
        };

        private static string GetTypeText(CourseType type) => type switch
        {
            CourseType.Recorded => "مسجلة",
            CourseType.Live => "مباشرة",
            CourseType.Hybrid => "مدمجة",
            _ => type.ToString()
        };

        private static string GetStatusText(CourseStatus status) => status switch
        {
            CourseStatus.Draft => "مسودة",
            CourseStatus.PendingReview => "قيد المراجعة",
            CourseStatus.Published => "منشورة",
            CourseStatus.Archived => "مؤرشفة",
            CourseStatus.Rejected => "مرفوضة",
            _ => status.ToString()
        };
    }
}
