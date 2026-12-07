using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Supervisor.Controllers
{
    [Area("Supervisor")]
    [Authorize(Roles = "CourseSupervisor")]
    public class LiveSessionsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public LiveSessionsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        private async Task<int> GetSupervisorProfileId()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var profile = await _db.SupervisorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            return profile?.Id ?? 0;
        }

        private IQueryable<int> GetAssignedCourseIdsQuery(int supervisorId)
        {
            return _db.CourseSupervisors
                .Where(cs => cs.SupervisorId == supervisorId)
                .Select(cs => cs.CourseId);
        }

        private async Task<LiveSession?> GetAssignedSessionAsync(int id, int supervisorId)
        {
            var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);
            return await _db.LiveSessions
                .Include(s => s.Course)
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted && courseIdsQuery.Contains(s.CourseId));
        }

        public async Task<IActionResult> Index(int? courseId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);

            var query = _db.LiveSessions
                .Where(s => courseIdsQuery.Contains(s.CourseId) && !s.IsDeleted)
                .Include(s => s.Course)
                .AsQueryable();

            if (courseId.HasValue)
                query = query.Where(s => s.CourseId == courseId.Value);

            var sessions = await query.OrderByDescending(s => s.ScheduledStartTime).ToListAsync();

            ViewBag.Courses = await _db.Courses.Where(c => courseIdsQuery.Contains(c.Id)).ToListAsync();
            ViewBag.CourseId = courseId;
            ViewBag.PageTitle = "الجلسات المباشرة";
            return View(sessions);
        }

        public async Task<IActionResult> Create(int courseId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var hasAccess = await _db.CourseSupervisors
                .AnyAsync(cs => cs.SupervisorId == supervisorId && cs.CourseId == courseId);
            if (!hasAccess)
            {
                TempData["Error"] = "ليس لديك صلاحية الوصول إلى هذه الدورة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.CourseId = courseId;
            ViewBag.CourseTitle = (await _db.Courses.FindAsync(courseId))?.Title ?? "";
            ViewBag.PageTitle = "إنشاء جلسة جديدة";
            return View(new LiveSession { CourseId = courseId, ScheduledStartTime = DateTime.UtcNow.AddHours(1), ScheduledEndTime = DateTime.UtcNow.AddHours(2) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(LiveSession model)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            ModelState.Remove("Course");
            ModelState.Remove("Instructor");
            ModelState.Remove("Supervisor");
            ModelState.Remove("Schedule");

            if (!ModelState.IsValid)
            {
                ViewBag.CourseId = model.CourseId;
                ViewBag.CourseTitle = (await _db.Courses.FindAsync(model.CourseId))?.Title ?? "";
                ViewBag.PageTitle = "إنشاء جلسة جديدة";
                return View(model);
            }

            var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);
            var course = await _db.Courses.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == model.CourseId && courseIdsQuery.Contains(c.Id));
            if (course == null) return Forbid();

            try
            {
                model.SupervisorId = supervisorId;
                model.InstructorId = course.InstructorId; // never trust client-supplied instructor id
                model.Status = LiveSessionStatus.Scheduled;
                model.CreatedAt = DateTime.UtcNow;

                _db.LiveSessions.Add(model);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إنشاء الجلسة بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
                ViewBag.CourseId = model.CourseId;
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Start(int id)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var session = await GetAssignedSessionAsync(id, supervisorId);
            if (session == null)
            {
                TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                return RedirectToAction(nameof(Index));
            }

            session.Status = LiveSessionStatus.Live;
            session.ActualStartTime = DateTime.UtcNow;
            session.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم بدء الجلسة";
            return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> End(int id)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var session = await GetAssignedSessionAsync(id, supervisorId);
            if (session == null)
            {
                TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                return RedirectToAction(nameof(Index));
            }

            session.Status = LiveSessionStatus.Completed;
            session.ActualEndTime = DateTime.UtcNow;
            session.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم إنهاء الجلسة";
            return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var session = await GetAssignedSessionAsync(id, supervisorId);
            if (session == null)
            {
                TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                return RedirectToAction(nameof(Index));
            }

            session.IsDeleted = true;
            session.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم حذف الجلسة";
            return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
        }

        public Task<IActionResult> RecordAttendance(int id)
        {
            return Task.FromResult<IActionResult>(RedirectToAction("Index", "Attendance", new { area = "Supervisor", liveSessionId = id }));
        }

        public async Task<IActionResult> Join(int id)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var session = await GetAssignedSessionAsync(id, supervisorId);
            if (session == null)
            {
                TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Session = session;
            ViewBag.PageTitle = $"بث مباشر: {session.Title}";
            return View("Room");
        }
    }
}
