using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ScheduleController : Controller
    {
        private readonly ApplicationDbContext _db;

        public ScheduleController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(int? courseId)
        {
            var schedules = _db.CourseSchedules
                .Include(s => s.Course).ThenInclude(c => c.Instructor).ThenInclude(i => i!.User)
                .AsQueryable();

            if (courseId.HasValue)
                schedules = schedules.Where(s => s.CourseId == courseId);

            ViewBag.CourseId = courseId;
            ViewBag.CourseList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                await _db.Courses.Include(c => c.Instructor).ThenInclude(i => i!.User).ToListAsync(), "Id", "Title", courseId);

            var list = await schedules.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ToListAsync();

            var days = new[] { DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
            var grouped = days.ToDictionary(d => d, d => list.Where(s => s.DayOfWeek == d).ToList());
            ViewBag.Grouped = grouped;
            ViewBag.PageTitle = "الجدول الأسبوعي";
            return View();
        }

        public async Task<IActionResult> Create(int? courseId)
        {
            ViewBag.CourseList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                await _db.Courses.Include(c => c.Instructor).ThenInclude(i => i!.User).ToListAsync(), "Id", "Title", courseId);
            ViewBag.PageTitle = "إضافة موعد جديد";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CourseSchedule model)
        {
            ModelState.Remove(nameof(CourseSchedule.Course));
            ModelState.Remove(nameof(CourseSchedule.LiveSessions));

            if (!ModelState.IsValid)
            {
                ViewBag.CourseList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                    await _db.Courses.Include(c => c.Instructor).ThenInclude(i => i!.User).ToListAsync(), "Id", "Title", model.CourseId);
                ViewBag.PageTitle = "إضافة موعد جديد";
                return View(model);
            }

            _db.CourseSchedules.Add(model);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم إضافة الموعد بنجاح";
            return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
        }

        public async Task<IActionResult> Edit(int id)
        {
            var schedule = await _db.CourseSchedules.FindAsync(id);
            if (schedule == null) return NotFound();

            ViewBag.CourseList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                await _db.Courses.Include(c => c.Instructor).ThenInclude(i => i!.User).ToListAsync(), "Id", "Title", schedule.CourseId);
            ViewBag.PageTitle = "تعديل الموعد";
            return View(schedule);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, CourseSchedule model)
        {
            var schedule = await _db.CourseSchedules.FindAsync(id);
            if (schedule == null) return NotFound();

            ModelState.Remove(nameof(CourseSchedule.Course));
            ModelState.Remove(nameof(CourseSchedule.LiveSessions));

            if (!ModelState.IsValid)
            {
                ViewBag.CourseList = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                    await _db.Courses.Include(c => c.Instructor).ThenInclude(i => i!.User).ToListAsync(), "Id", "Title", model.CourseId);
                ViewBag.PageTitle = "تعديل الموعد";
                return View(model);
            }

            schedule.CourseId = model.CourseId;
            schedule.DayOfWeek = model.DayOfWeek;
            schedule.StartTime = model.StartTime;
            schedule.EndTime = model.EndTime;
            schedule.Location = model.Location;
            schedule.MeetingUrl = model.MeetingUrl;
            schedule.StartDate = model.StartDate;
            schedule.EndDate = model.EndDate;
            schedule.IsRecurring = model.IsRecurring;
            schedule.MaxAttendees = model.MaxAttendees;
            schedule.Notes = model.Notes;
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم تعديل الموعد بنجاح";
            return RedirectToAction(nameof(Index), new { courseId = schedule.CourseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var schedule = await _db.CourseSchedules.FindAsync(id);
            if (schedule == null) return NotFound();

            var courseId = schedule.CourseId;
            _db.CourseSchedules.Remove(schedule);
            await _db.SaveChangesAsync();
            TempData["Success"] = "تم حذف الموعد";
            return RedirectToAction(nameof(Index), new { courseId });
        }
    }
}
