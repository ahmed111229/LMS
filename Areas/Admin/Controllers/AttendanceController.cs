using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AttendanceController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(int? courseId, int? sessionId, string? status, int page = 1)
        {
            const int pageSize = 30;

            var query = _db.Attendances
                .Include(a => a.Student)
                .Include(a => a.LiveSession)
                    .ThenInclude(s => s.Course)
                .AsQueryable();

            if (courseId.HasValue)
                query = query.Where(a => a.LiveSession.CourseId == courseId.Value);

            if (sessionId.HasValue)
                query = query.Where(a => a.LiveSessionId == sessionId.Value);

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<AttendanceStatus>(status, out var statusEnum))
                query = query.Where(a => a.Status == statusEnum);

            var total = await query.CountAsync();
            var records = await query
                .OrderByDescending(a => a.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var totalPresent = await query.CountAsync(a => a.Status == AttendanceStatus.Present);
            var totalAbsent = await query.CountAsync(a => a.Status == AttendanceStatus.Absent);
            var totalLate = await query.CountAsync(a => a.Status == AttendanceStatus.Late);
            var totalExcused = await query.CountAsync(a => a.Status == AttendanceStatus.Excused);

            ViewBag.Attendances = records;
            ViewBag.Courses = await _db.Courses.Where(c => c.Status == CourseStatus.Published).OrderBy(c => c.Title).ToListAsync();
            ViewBag.Sessions = sessionId.HasValue
                ? await _db.LiveSessions.Where(s => s.CourseId == courseId).OrderBy(s => s.ScheduledStartTime).ToListAsync()
                : new List<LiveSession>();
            ViewBag.CourseId = courseId;
            ViewBag.SessionId = sessionId;
            ViewBag.StatusFilter = status;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.TotalRecords = total;
            ViewBag.TotalPresent = totalPresent;
            ViewBag.TotalAbsent = totalAbsent;
            ViewBag.TotalLate = totalLate;
            ViewBag.TotalExcused = totalExcused;
            ViewBag.PageTitle = "إدارة الحضور";
            return View();
        }
    }
}
