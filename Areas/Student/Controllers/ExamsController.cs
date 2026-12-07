using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Student.Controllers
{
    [Area("Student")]
    [Authorize(Roles = "Student")]
    public class ExamsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public ExamsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var enrolledCourseIdsQuery = _db.Enrollments
                .Where(e => e.StudentId == userId && e.Status == EnrollmentStatus.Active)
                .Select(e => e.CourseId);

            var exams = await _db.Exams
                .Where(e => enrolledCourseIdsQuery.Contains(e.CourseId) && e.IsPublished)
                .Include(e => e.Course)
                .Include(e => e.Attempts.Where(a => a.StudentId == userId))
                .OrderBy(e => e.AvailableFrom)
                .ToListAsync();

            var now = DateTime.UtcNow;
            var availableExams = exams
                .Where(e => (!e.AvailableFrom.HasValue || e.AvailableFrom <= now) &&
                            (!e.AvailableUntil.HasValue || e.AvailableUntil >= now))
                .ToList();

            ViewBag.AvailableExams = availableExams;
            ViewBag.UpcomingExams = exams.Where(e => e.AvailableFrom.HasValue && e.AvailableFrom > now).ToList();
            ViewBag.PageTitle = "الاختبارات المتاحة";
            return View();
        }

        public async Task<IActionResult> TakeExam(int id)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var exam = await _db.Exams
                .Include(e => e.Course)
                .Include(e => e.Attempts.Where(a => a.StudentId == userId))
                .Include(e => e.Questions.OrderBy(q => q.Order))
                    .ThenInclude(q => q.Options.OrderBy(o => o.Order))
                .FirstOrDefaultAsync(e => e.Id == id && e.IsPublished);

            if (exam == null)
            {
                TempData["Error"] = "الاختبار غير موجود";
                return RedirectToAction(nameof(Index));
            }

            var enrolled = await _db.Enrollments.AnyAsync(e =>
                e.StudentId == userId && e.CourseId == exam.CourseId && e.Status == EnrollmentStatus.Active);

            if (!enrolled)
            {
                TempData["Error"] = "يجب أن تكون مسجلاً في الدورة لأداء الاختبار";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.UtcNow;
            if (exam.AvailableFrom.HasValue && exam.AvailableFrom > now)
            {
                TempData["Error"] = "الاختبار غير متاح بعد";
                return RedirectToAction(nameof(Index));
            }
            if (exam.AvailableUntil.HasValue && exam.AvailableUntil < now)
            {
                TempData["Error"] = "انتهت مدة الاختبار";
                return RedirectToAction(nameof(Index));
            }

            var completedAttempts = exam.Attempts.Count(a => a.Status != ExamAttemptStatus.InProgress);
            if (completedAttempts >= exam.MaxAttempts)
            {
                TempData["Error"] = "لقد استنفذت عدد المحاولات المسموح بها لهذا الاختبار";
                return RedirectToAction(nameof(Index));
            }

            var inProgressAttempt = exam.Attempts.FirstOrDefault(a => a.Status == ExamAttemptStatus.InProgress);
            ExamAttempt attempt;

            if (inProgressAttempt != null)
            {
                attempt = inProgressAttempt;
                var elapsed = (now - attempt.StartedAt).TotalMinutes;
                if (elapsed > exam.DurationMinutes)
                {
                    attempt.Status = ExamAttemptStatus.Expired;
                    attempt.TimeSpentMinutes = exam.DurationMinutes;
                    attempt.SubmittedAt = now;
                    await _db.SaveChangesAsync();

                    TempData["Error"] = "انتهى الوقت المخصص للاختبار";
                    return RedirectToAction(nameof(Results), new { id = attempt.Id });
                }

                ViewBag.RemainingMinutes = exam.DurationMinutes - (int)elapsed;
            }
            else
            {
                var enrollment = await _db.Enrollments
                    .FirstOrDefaultAsync(e => e.StudentId == userId && e.CourseId == exam.CourseId);

                attempt = new ExamAttempt
                {
                    ExamId = id,
                    StudentId = userId,
                    EnrollmentId = enrollment?.Id,
                    AttemptNumber = completedAttempts + 1,
                    Status = ExamAttemptStatus.InProgress,
                    StartedAt = now,
                    TotalMarks = exam.TotalMarks
                };

                _db.ExamAttempts.Add(attempt);
                await _db.SaveChangesAsync();

                ViewBag.RemainingMinutes = exam.DurationMinutes;
            }

            ViewBag.Exam = exam;
            ViewBag.Attempt = attempt;
            ViewBag.PageTitle = exam.Title;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitExam(int attemptId, Dictionary<int, int> answers)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            try
            {
                var attempt = await _db.ExamAttempts
                    .Include(a => a.Exam).ThenInclude(e => e.Questions).ThenInclude(q => q.Options)
                    .Include(a => a.Answers)
                    .FirstOrDefaultAsync(a => a.Id == attemptId && a.StudentId == userId);

                if (attempt == null)
                {
                    TempData["Error"] = "المحاولة غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                if (attempt.Status != ExamAttemptStatus.InProgress)
                {
                    TempData["Error"] = "تم تقديم هذه المحاولة بالفعل";
                    return RedirectToAction(nameof(Results), new { id = attempt.Id });
                }

                if (attempt.Answers.Any())
                    _db.ExamAnswers.RemoveRange(attempt.Answers);

                int obtainedMarks = 0;
                foreach (var kvp in answers)
                {
                    var questionId = kvp.Key;
                    var optionId = kvp.Value;

                    var question = attempt.Exam.Questions.FirstOrDefault(q => q.Id == questionId);
                    if (question == null) continue;

                    var selectedOption = question.Options.FirstOrDefault(o => o.Id == optionId);
                    var isCorrect = selectedOption?.IsCorrect ?? false;

                    _db.ExamAnswers.Add(new ExamAnswer
                    {
                        AttemptId = attemptId,
                        QuestionId = questionId,
                        SelectedOptionId = optionId,
                        IsCorrect = isCorrect,
                        MarksObtained = isCorrect ? question.Marks : 0
                    });

                    if (isCorrect)
                        obtainedMarks += question.Marks;
                }

                attempt.ObtainedMarks = obtainedMarks;
                attempt.TotalMarks = attempt.Exam.TotalMarks;
                attempt.Percentage = attempt.TotalMarks > 0
                    ? Math.Round((double)obtainedMarks / attempt.TotalMarks * 100, 2)
                    : 0;
                attempt.IsPassed = attempt.Percentage >= attempt.Exam.PassingScore;
                attempt.SubmittedAt = DateTime.UtcNow;
                attempt.TimeSpentMinutes = (int)(DateTime.UtcNow - attempt.StartedAt).TotalMinutes;
                attempt.Status = attempt.Exam.ShowResultsImmediately ? ExamAttemptStatus.Graded : ExamAttemptStatus.Submitted;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تقديم الاختبار بنجاح";
                return RedirectToAction(nameof(Results), new { id = attempt.Id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تقديم الاختبار: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        public async Task<IActionResult> Results(int id)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var attempt = await _db.ExamAttempts
                .Include(a => a.Exam).ThenInclude(e => e.Course)
                .Include(a => a.Exam).ThenInclude(e => e.Questions.OrderBy(q => q.Order))
                    .ThenInclude(q => q.Options.OrderBy(o => o.Order))
                .Include(a => a.Answers)
                .FirstOrDefaultAsync(a => a.Id == id && a.StudentId == userId);

            if (attempt == null)
            {
                TempData["Error"] = "المحاولة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Attempt = attempt;
            ViewBag.Exam = attempt.Exam;
            ViewBag.PageTitle = $"نتيجة: {attempt.Exam.Title}";
            return View();
        }
    }
}
