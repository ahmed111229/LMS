using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Instructor.Controllers
{
    [Area("Instructor")]
    [Authorize(Roles = "Instructor")]
    public class ExamsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public ExamsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        private async Task<int> GetInstructorProfileId()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var profile = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            return profile?.Id ?? 0;
        }

        public async Task<IActionResult> Index(int? courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            if (courseId.HasValue)
            {
                var course = await _db.Courses
                    .Where(c => c.Id == courseId && c.InstructorId == instructorId)
                    .Include(c => c.Exams)
                    .FirstOrDefaultAsync();

                if (course == null)
                {
                    TempData["Error"] = "الدورة غير موجودة أو لا تملك صلاحية الوصول";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                ViewBag.Course = course;
                ViewBag.PageTitle = $"الاختبارات: {course.Title}";
                ViewBag.Courses = null;
                return View(course.Exams.OrderByDescending(e => e.CreatedAt).ToList());
            }

            var courses = await _db.Courses
                .Where(c => c.InstructorId == instructorId)
                .Include(c => c.Exams)
                .OrderBy(c => c.Title)
                .ToListAsync();

            var allExams = courses
                .Where(c => c.Exams.Any())
                .SelectMany(c => c.Exams.Select(e => new { Exam = e, CourseTitle = c.Title }))
                .OrderByDescending(x => x.Exam.CreatedAt)
                .ToList();

            ViewBag.Course = null;
            ViewBag.Courses = courses;
            ViewBag.AllExams = allExams;
            ViewBag.PageTitle = "الاختبارات";
            return View(new List<Exam>());
        }

        public async Task<IActionResult> Create(int courseId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var course = await _db.Courses
                .FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == instructorId);

            if (course == null)
            {
                TempData["Error"] = "الدورة غير موجودة";
                return RedirectToAction("Index", "Courses", new { area = "Instructor" });
            }

            ViewBag.Course = course;
            ViewBag.ExamTypes = GetExamTypes();
            ViewBag.PageTitle = "إنشاء اختبار جديد";
            return View(new Exam { CourseId = courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Exam model)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            if (!ModelState.IsValid)
            {
                ViewBag.Course = await _db.Courses.FindAsync(model.CourseId);
                ViewBag.ExamTypes = GetExamTypes();
                ViewBag.PageTitle = "إنشاء اختبار جديد";
                return View(model);
            }

            try
            {
                var course = await _db.Courses
                    .FirstOrDefaultAsync(c => c.Id == model.CourseId && c.InstructorId == instructorId);

                if (course == null)
                {
                    TempData["Error"] = "الدورة غير موجودة";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                _db.Exams.Add(model);
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إنشاء الاختبار بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء إنشاء الاختبار: {ex.Message}";
                return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
            }
        }

        public async Task<IActionResult> Edit(int id)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var exam = await _db.Exams
                .Include(e => e.Course)
                .FirstOrDefaultAsync(e => e.Id == id && e.Course!.InstructorId == instructorId);

            if (exam == null)
            {
                TempData["Error"] = "الاختبار غير موجود أو لا تملك صلاحية تعديله";
                return RedirectToAction("Index", "Courses", new { area = "Instructor" });
            }

            ViewBag.ExamTypes = GetExamTypes();
            ViewBag.PageTitle = $"تعديل: {exam.Title}";
            return View(exam);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Exam model)
        {
            if (id != model.Id)
            {
                TempData["Error"] = "معرف الاختبار غير متطابق";
                return RedirectToAction("Index", "Courses", new { area = "Instructor" });
            }

            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            if (!ModelState.IsValid)
            {
                ViewBag.ExamTypes = GetExamTypes();
                ViewBag.PageTitle = "تعديل الاختبار";
                return View(model);
            }

            try
            {
                var exam = await _db.Exams
                    .Include(e => e.Course)
                    .FirstOrDefaultAsync(e => e.Id == id && e.Course!.InstructorId == instructorId);

                if (exam == null)
                {
                    TempData["Error"] = "الاختبار غير موجود";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                exam.Title = model.Title;
                exam.Description = model.Description;
                exam.Type = model.Type;
                exam.DurationMinutes = model.DurationMinutes;
                exam.PassingScore = model.PassingScore;
                exam.MaxAttempts = model.MaxAttempts;
                exam.ShuffleQuestions = model.ShuffleQuestions;
                exam.ShuffleOptions = model.ShuffleOptions;
                exam.ShowResultsImmediately = model.ShowResultsImmediately;
                exam.ShowCorrectAnswers = model.ShowCorrectAnswers;
                exam.AvailableFrom = model.AvailableFrom;
                exam.AvailableUntil = model.AvailableUntil;
                exam.IsPublished = model.IsPublished;
                exam.Instructions = model.Instructions;
                exam.RequireProctoring = model.RequireProctoring;
                exam.ModuleId = model.ModuleId;
                exam.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث الاختبار بنجاح";
                return RedirectToAction(nameof(Index), new { courseId = exam.CourseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تحديث الاختبار: {ex.Message}";
                return RedirectToAction("Index", "Courses", new { area = "Instructor" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            try
            {
                var exam = await _db.Exams
                    .Include(e => e.Course)
                    .Include(e => e.Attempts)
                    .FirstOrDefaultAsync(e => e.Id == id && e.Course!.InstructorId == instructorId);

                if (exam == null)
                {
                    TempData["Error"] = "الاختبار غير موجود";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                if (exam.Attempts.Any())
                {
                    TempData["Error"] = "لا يمكن حذف الاختبار حيث توجد محاولات سابقة مرتبطة به";
                    return RedirectToAction(nameof(Index), new { courseId = exam.CourseId });
                }

                var courseId = exam.CourseId;
                _db.Exams.Remove(exam);
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم حذف الاختبار بنجاح";
                return RedirectToAction(nameof(Index), new { courseId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء حذف الاختبار: {ex.Message}";
                return RedirectToAction("Index", "Courses", new { area = "Instructor" });
            }
        }

        public async Task<IActionResult> ManageQuestions(int examId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            var exam = await _db.Exams
                .Include(e => e.Course)
                .Include(e => e.Questions.OrderBy(q => q.Order))
                    .ThenInclude(q => q.Options.OrderBy(o => o.Order))
                .FirstOrDefaultAsync(e => e.Id == examId && e.Course!.InstructorId == instructorId);

            if (exam == null)
            {
                TempData["Error"] = "الاختبار غير موجود";
                return RedirectToAction("Index", "Courses", new { area = "Instructor" });
            }

            ViewBag.Exam = exam;
            ViewBag.QuestionTypes = new List<SelectListItem>
            {
                new SelectListItem { Value = "1", Text = "اختيار من متعدد" },
                new SelectListItem { Value = "2", Text = "صح/خطأ" }
            };
            ViewBag.PageTitle = $"أسئلة: {exam.Title}";
            return View(exam.Questions.ToList());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddQuestion(int examId, string questionText, int marks, int order, int questionType, string[]? optionTexts, bool[]? isCorrect, string? correctAnswer)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            try
            {
                var exam = await _db.Exams
                    .Include(e => e.Questions)
                    .FirstOrDefaultAsync(e => e.Id == examId && e.Course!.InstructorId == instructorId);

                if (exam == null)
                {
                    TempData["Error"] = "الاختبار غير موجود";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                var type = (QuestionType)questionType;
                var question = new ExamQuestion
                {
                    ExamId = examId,
                    QuestionText = questionText,
                    Marks = marks,
                    Order = order > 0 ? order : exam.Questions.Count + 1,
                    Type = type
                };

                _db.ExamQuestions.Add(question);
                await _db.SaveChangesAsync();

                if (type == QuestionType.MultipleChoice && optionTexts != null)
                {
                    for (int i = 0; i < optionTexts.Length; i++)
                    {
                        if (string.IsNullOrWhiteSpace(optionTexts[i])) continue;
                        _db.ExamOptions.Add(new ExamOption
                        {
                            QuestionId = question.Id,
                            OptionText = optionTexts[i],
                            IsCorrect = isCorrect != null && i < isCorrect.Length && isCorrect[i],
                            Order = i + 1
                        });
                    }
                }
                else if (type == QuestionType.TrueFalse)
                {
                    _db.ExamOptions.Add(new ExamOption { QuestionId = question.Id, OptionText = "صح", IsCorrect = correctAnswer == "true", Order = 1 });
                    _db.ExamOptions.Add(new ExamOption { QuestionId = question.Id, OptionText = "خطأ", IsCorrect = correctAnswer == "false", Order = 2 });
                }

                await _db.SaveChangesAsync();

                exam.QuestionsCount = await _db.ExamQuestions.CountAsync(q => q.ExamId == examId);
                exam.TotalMarks = await _db.ExamQuestions.Where(q => q.ExamId == examId).SumAsync(q => q.Marks);
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إضافة السؤال بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء إضافة السؤال: {ex.Message}";
            }

            return RedirectToAction(nameof(ManageQuestions), new { examId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditQuestion(int id, int examId, string questionText, int marks, int order, int questionType, string[]? optionTexts, bool[]? isCorrect, string? correctAnswer)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            try
            {
                var question = await _db.ExamQuestions
                    .Include(q => q.Exam).ThenInclude(e => e.Course)
                    .Include(q => q.Options)
                    .FirstOrDefaultAsync(q => q.Id == id && q.Exam!.Course!.InstructorId == instructorId);

                if (question == null)
                {
                    TempData["Error"] = "السؤال غير موجود";
                    return RedirectToAction(nameof(ManageQuestions), new { examId });
                }

                // The question is already verified as ours; derive its exam from the
                // database instead of trusting a separate client-supplied examId.
                examId = question.ExamId;

                var type = (QuestionType)questionType;
                question.QuestionText = questionText;
                question.Marks = marks;
                question.Order = order;
                question.Type = type;
                question.UpdatedAt = DateTime.UtcNow;

                _db.ExamOptions.RemoveRange(question.Options);
                question.Options.Clear();

                if (type == QuestionType.MultipleChoice && optionTexts != null)
                {
                    for (int i = 0; i < optionTexts.Length; i++)
                    {
                        if (string.IsNullOrWhiteSpace(optionTexts[i])) continue;
                        _db.ExamOptions.Add(new ExamOption
                        {
                            QuestionId = question.Id,
                            OptionText = optionTexts[i],
                            IsCorrect = isCorrect != null && i < isCorrect.Length && isCorrect[i],
                            Order = i + 1
                        });
                    }
                }
                else if (type == QuestionType.TrueFalse)
                {
                    _db.ExamOptions.Add(new ExamOption { QuestionId = question.Id, OptionText = "صح", IsCorrect = correctAnswer == "true", Order = 1 });
                    _db.ExamOptions.Add(new ExamOption { QuestionId = question.Id, OptionText = "خطأ", IsCorrect = correctAnswer == "false", Order = 2 });
                }

                var exam = await _db.Exams.FindAsync(examId);
                if (exam != null)
                {
                    exam.QuestionsCount = await _db.ExamQuestions.CountAsync(q => q.ExamId == examId);
                    exam.TotalMarks = await _db.ExamQuestions.Where(q => q.ExamId == examId).SumAsync(q => q.Marks);
                }

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث السؤال بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء تحديث السؤال: {ex.Message}";
            }

            return RedirectToAction(nameof(ManageQuestions), new { examId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteQuestion(int id, int examId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            try
            {
                var question = await _db.ExamQuestions
                    .Include(q => q.Exam).ThenInclude(e => e.Course)
                    .FirstOrDefaultAsync(q => q.Id == id && q.Exam!.Course!.InstructorId == instructorId);

                if (question == null)
                {
                    TempData["Error"] = "السؤال غير موجود";
                    return RedirectToAction(nameof(ManageQuestions), new { examId });
                }

                // Derive the exam from the owned question (see EditQuestion).
                examId = question.ExamId;

                _db.ExamQuestions.Remove(question);
                await _db.SaveChangesAsync();

                var exam = await _db.Exams.FindAsync(examId);
                if (exam != null)
                {
                    exam.QuestionsCount = await _db.ExamQuestions.CountAsync(q => q.ExamId == examId);
                    exam.TotalMarks = await _db.ExamQuestions.Where(q => q.ExamId == examId).SumAsync(q => q.Marks);
                    await _db.SaveChangesAsync();
                }

                TempData["Success"] = "تم حذف السؤال بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء حذف السؤال: {ex.Message}";
            }

            return RedirectToAction(nameof(ManageQuestions), new { examId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCorrectAnswer(int questionId, int optionId)
        {
            var instructorId = await GetInstructorProfileId();
            if (instructorId == 0) return Forbid();

            ExamQuestion? question = null;
            try
            {
                question = await _db.ExamQuestions
                    .Include(q => q.Exam).ThenInclude(e => e.Course)
                    .Include(q => q.Options)
                    .FirstOrDefaultAsync(q => q.Id == questionId && q.Exam!.Course!.InstructorId == instructorId);

                if (question == null)
                {
                    TempData["Error"] = "السؤال غير موجود";
                    return RedirectToAction("Index", "Courses", new { area = "Instructor" });
                }

                foreach (var opt in question.Options)
                    opt.IsCorrect = opt.Id == optionId;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تعيين الإجابة الصحيحة بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(ManageQuestions), new { examId = question!.ExamId });
        }

        private static List<SelectListItem> GetExamTypes()
        {
            return new List<SelectListItem>
            {
                new SelectListItem { Value = "1", Text = "اختبار قصير" },
                new SelectListItem { Value = "2", Text = "اختصاص منتصف الفصل" },
                new SelectListItem { Value = "3", Text = "اختبار نهائي" },
                new SelectListItem { Value = "4", Text = "واجب" },
                new SelectListItem { Value = "5", Text = "تدريب" },
                new SelectListItem { Value = "6", Text = "شهادة" }
            };
        }
    }
}
