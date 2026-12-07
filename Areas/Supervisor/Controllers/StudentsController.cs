using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Supervisor.Controllers
{
    [Area("Supervisor")]
    [Authorize(Roles = "CourseSupervisor")]
    public class StudentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public StudentsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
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

        public async Task<IActionResult> Index(int? courseId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var courseIdsQuery = GetAssignedCourseIdsQuery(supervisorId);

            var query = _db.Enrollments
                .Where(e => courseIdsQuery.Contains(e.CourseId))
                .Include(e => e.Student)
                .Include(e => e.Course)
                .AsQueryable();

            if (courseId.HasValue)
                query = query.Where(e => e.CourseId == courseId.Value);

            var enrollments = await query.OrderByDescending(e => e.EnrolledAt).ToListAsync();

            ViewBag.Enrollments = enrollments;
            ViewBag.Courses = await _db.Courses.Where(c => courseIdsQuery.Contains(c.Id)).ToListAsync();
            ViewBag.CourseId = courseId;
            ViewBag.PageTitle = "الطلاب";
            return View();
        }

        public async Task<IActionResult> AddStudent(int courseId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var hasAccess = await _db.CourseSupervisors
                .AnyAsync(cs => cs.SupervisorId == supervisorId && cs.CourseId == courseId);
            if (!hasAccess)
            {
                TempData["Error"] = "ليس لديك صلاحية";
                return RedirectToAction(nameof(Index));
            }

            var course = await _db.Courses.FindAsync(courseId);
            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            var enrolledIds = await _db.Enrollments
                .Where(e => e.CourseId == courseId)
                .Select(e => e.StudentId)
                .ToListAsync();

            var availableStudents = await _db.StudentProfiles
                .Where(s => !enrolledIds.Contains(s.UserId))
                .Include(s => s.User)
                .ToListAsync();

            ViewBag.Course = course;
            ViewBag.AvailableStudents = availableStudents;
            ViewBag.PageTitle = $"إضافة طالب: {course.Title}";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddStudent(int courseId, int studentId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            try
            {
                var hasAccess = await _db.CourseSupervisors
                    .AnyAsync(cs => cs.SupervisorId == supervisorId && cs.CourseId == courseId);
                if (!hasAccess)
                {
                    TempData["Error"] = "ليس لديك صلاحية";
                    return RedirectToAction(nameof(Index));
                }

                var isValidStudent = await _db.StudentProfiles
                    .AnyAsync(s => s.UserId == studentId && s.User.IsActive);
                if (!isValidStudent) return Forbid();

                var existing = await _db.Enrollments
                    .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);
                if (existing)
                {
                    TempData["Error"] = "الطالب مسجل بالفعل";
                    return RedirectToAction(nameof(AddStudent), new { courseId });
                }

                var enrollment = new Enrollment
                {
                    StudentId = studentId,
                    CourseId = courseId,
                    Status = EnrollmentStatus.Active,
                    Source = EnrollmentSource.Admin,
                    TotalAmount = 0,
                    PaidAmount = 0,
                    EnrolledAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow
                };

                _db.Enrollments.Add(enrollment);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إضافة الطالب بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(Index), new { courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveStudent(int enrollmentId)
        {
            var supervisorId = await GetSupervisorProfileId();
            if (supervisorId == 0) return Forbid();

            var enrollment = await _db.Enrollments.FindAsync(enrollmentId);
            if (enrollment == null)
            {
                TempData["Error"] = "التسجيل غير موجود";
                return RedirectToAction(nameof(Index));
            }

            var hasAccess = await _db.CourseSupervisors
                .AnyAsync(cs => cs.SupervisorId == supervisorId && cs.CourseId == enrollment.CourseId);
            if (!hasAccess)
            {
                TempData["Error"] = "ليس لديك صلاحية";
                return RedirectToAction(nameof(Index));
            }

            _db.Enrollments.Remove(enrollment);
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم إزالة الطالب";
            return RedirectToAction(nameof(Index), new { courseId = enrollment.CourseId });
        }
    }
}
