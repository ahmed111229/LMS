using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Instructor.Controllers
{
    [Area("Instructor")]
    [Authorize(Roles = "Instructor")]
    public class LiveSessionsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public LiveSessionsController(ApplicationDbContext db)
        {
            _db = db;
        }

        private async Task<int?> GetInstructorProfileIdAsync()
        {
            var userName = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userName)) return null;

            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserName == userName);
            if (user == null) return null;

            var instructor = await _db.InstructorProfiles.AsNoTracking().FirstOrDefaultAsync(i => i.UserId == user.Id);
            return instructor?.Id;
        }

        // Ownership is based on the course, not on a client-supplied id: sessions
        // created by supervisors must still be manageable by the course instructor.
        private async Task<LiveSession?> GetOwnedSessionAsync(int id)
        {
            var instructorId = await GetInstructorProfileIdAsync();
            if (instructorId == null) return null;

            return await _db.LiveSessions
                .Include(s => s.Course)
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted && s.Course.InstructorId == instructorId);
        }

        public async Task<IActionResult> Index(int courseId)
        {
            try
            {
                var course = await _db.Courses
                    .Include(c => c.Instructor)
                    .FirstOrDefaultAsync(c => c.Id == courseId && !c.IsDeleted);

                if (course == null)
                {
                    TempData["Error"] = "الدورة غير موجودة";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name);
                var instructor = await _db.InstructorProfiles
                    .FirstOrDefaultAsync(i => i.UserId == user!.Id);

                if (course.InstructorId != instructor?.Id)
                {
                    TempData["Error"] = "ليس لديك صلاحية الوصول إلى هذه الدورة";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                var sessions = await _db.LiveSessions
                    .Where(s => s.CourseId == courseId && !s.IsDeleted)
                    .OrderBy(s => s.ScheduledStartTime)
                    .ToListAsync();

                ViewBag.Course = course;
                return View(sessions);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحميل الجلسات: " + ex.Message;
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Create(int courseId)
        {
            try
            {
                var course = await _db.Courses
                    .Include(c => c.Instructor)
                    .FirstOrDefaultAsync(c => c.Id == courseId && !c.IsDeleted);

                if (course == null)
                {
                    TempData["Error"] = "الدورة غير موجودة";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name);
                var instructor = await _db.InstructorProfiles
                    .FirstOrDefaultAsync(i => i.UserId == user!.Id);

                if (course.InstructorId != instructor?.Id)
                {
                    TempData["Error"] = "ليس لديك صلاحية الوصول إلى هذه الدورة";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                ViewBag.Course = course;
                return View(new LiveSession { CourseId = courseId, ScheduledStartTime = DateTime.UtcNow.AddHours(1), ScheduledEndTime = DateTime.UtcNow.AddHours(2) });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(LiveSession model)
        {
            try
            {
                ModelState.Remove("Course");
                ModelState.Remove("Instructor");
                ModelState.Remove("Supervisor");
                ModelState.Remove("Schedule");

                if (!ModelState.IsValid)
                {
                    var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == model.CourseId);
                    ViewBag.Course = course;
                    return View(model);
                }

                var instructorId = await GetInstructorProfileIdAsync();
                var ownsCourse = await _db.Courses
                    .AnyAsync(c => c.Id == model.CourseId && !c.IsDeleted && c.InstructorId == instructorId);
                if (instructorId == null || !ownsCourse)
                {
                    TempData["Error"] = "ليس لديك صلاحية إنشاء جلسة في هذه الدورة";
                    ViewBag.Course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == model.CourseId);
                    return View(model);
                }

                var session = new LiveSession
                {
                    Title = model.Title,
                    Description = model.Description,
                    CourseId = model.CourseId,
                    InstructorId = instructorId.Value,
                    ScheduledStartTime = model.ScheduledStartTime,
                    ScheduledEndTime = model.ScheduledEndTime,
                    MeetingUrl = model.MeetingUrl,
                    MeetingId = model.MeetingId,
                    MeetingPassword = model.MeetingPassword,
                    MaxAttendees = model.MaxAttendees,
                    IsNative = model.IsNative,
                    IsRecorded = model.IsRecorded,
                    AllowChat = model.AllowChat,
                    AllowScreenShare = model.AllowScreenShare,
                    Notes = model.Notes,
                    Status = LiveSessionStatus.Scheduled,
                    CreatedAt = DateTime.UtcNow
                };

                _db.LiveSessions.Add(session);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إنشاء الجلسة بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إنشاء الجلسة: " + ex.Message;
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                var session = await GetOwnedSessionAsync(id);

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                return View(session);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(LiveSession model)
        {
            try
            {
                ModelState.Remove("Course");
                ModelState.Remove("Instructor");
                ModelState.Remove("Supervisor");
                ModelState.Remove("Schedule");

                if (!ModelState.IsValid) return View(model);

                // Use the same ownership check as the GET action; never trust a bare id.
                var session = await GetOwnedSessionAsync(model.Id);
                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                session.Title = model.Title;
                session.Description = model.Description;
                session.ScheduledStartTime = model.ScheduledStartTime;
                session.ScheduledEndTime = model.ScheduledEndTime;
                session.MeetingUrl = model.MeetingUrl;
                session.MeetingId = model.MeetingId;
                session.MeetingPassword = model.MeetingPassword;
                session.MaxAttendees = model.MaxAttendees;
                session.IsNative = model.IsNative;
                session.IsRecorded = model.IsRecorded;
                session.AllowChat = model.AllowChat;
                session.AllowScreenShare = model.AllowScreenShare;
                session.Notes = model.Notes;
                session.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث الجلسة بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تحديث الجلسة: " + ex.Message;
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var session = await GetOwnedSessionAsync(id);
                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                session.IsDeleted = true;
                session.DeletedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم حذف الجلسة بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء حذف الجلسة: " + ex.Message;
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Start(int id)
        {
            try
            {
                var session = await GetOwnedSessionAsync(id);
                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                session.Status = LiveSessionStatus.Live;
                session.ActualStartTime = DateTime.UtcNow;
                session.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم بدء الجلسة بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء بدء الجلسة: " + ex.Message;
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> End(int id)
        {
            try
            {
                var session = await GetOwnedSessionAsync(id);
                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                session.Status = LiveSessionStatus.Completed;
                session.ActualEndTime = DateTime.UtcNow;
                session.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إنهاء الجلسة بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء إنهاء الجلسة: " + ex.Message;
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        public async Task<IActionResult> Join(int id)
        {
            try
            {
                var session = await GetOwnedSessionAsync(id);

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                ViewBag.Session = session;
                ViewBag.PageTitle = $"بث مباشر: {session.Title}";
                return View("Room");
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        public async Task<IActionResult> RecordAttendance(int id)
        {
            try
            {
                var session = await GetOwnedSessionAsync(id);

                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                var enrollments = await _db.Enrollments
                    .Include(e => e.Student)
                    .Where(e => e.CourseId == session.CourseId && e.Status == EnrollmentStatus.Active && !e.IsDeleted)
                    .ToListAsync();

                var existingAttendanceIds = await _db.Attendances
                    .Where(a => a.LiveSessionId == id)
                    .Select(a => a.StudentId)
                    .ToListAsync();

                return RedirectToAction("Index", "Attendance", new { area = "Instructor", liveSessionId = id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ: " + ex.Message;
                return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecordAttendance(int id, int[] studentIds, string[] statuses)
        {
            try
            {
                var session = await GetOwnedSessionAsync(id);
                if (session == null)
                {
                    TempData["Error"] = "الجلسة غير موجودة أو ليس لديك صلاحية الوصول إليها";
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                studentIds ??= Array.Empty<int>();
                statuses ??= Array.Empty<string>();

                var enrolledStudentIds = await _db.Enrollments
                    .Where(e => e.CourseId == session.CourseId && e.Status == EnrollmentStatus.Active && !e.IsDeleted)
                    .Select(e => e.StudentId)
                    .ToListAsync();

                var existingAttendance = await _db.Attendances
                    .Where(a => a.LiveSessionId == id)
                    .ToListAsync();
                _db.Attendances.RemoveRange(existingAttendance);

                for (int i = 0; i < studentIds.Length; i++)
                {
                    // Never record attendance for a student who is not enrolled in this course.
                    if (!enrolledStudentIds.Contains(studentIds[i])) continue;

                    var status = i < statuses.Length && Enum.TryParse<AttendanceStatus>(statuses[i], true, out var parsed)
                        ? parsed
                        : AttendanceStatus.Present;

                    _db.Attendances.Add(new Attendance
                    {
                        StudentId = studentIds[i],
                        LiveSessionId = id,
                        Status = status,
                        CheckInTime = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow
                    });
                }

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تسجيل الحضور بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = session.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "حدث خطأ أثناء تسجيل الحضور: " + ex.Message;
                return RedirectToAction(nameof(Index), new { courseId = 0 });
            }
        }
    }
}
