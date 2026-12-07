using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ExamsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public ExamsController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(string? search, string? status, int page = 1)
        {
            const int pageSize = 20;

            var query = _db.Exams
                .Include(e => e.Course)
                    .ThenInclude(c => c!.Instructor)
                        .ThenInclude(i => i!.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(e =>
                    e.Title.Contains(search) ||
                    e.Course!.Title.Contains(search));

            if (!string.IsNullOrWhiteSpace(status))
            {
                if (status == "published")
                    query = query.Where(e => e.IsPublished);
                else if (status == "draft")
                    query = query.Where(e => !e.IsPublished);
            }

            var total = await query.CountAsync();
            var exams = await query
                .OrderByDescending(e => e.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Exams = exams;
            ViewBag.Search = search;
            ViewBag.StatusFilter = status;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.TotalExams = total;
            ViewBag.PageTitle = "إدارة الاختبارات";
            return View();
        }

        public async Task<IActionResult> Details(int id)
        {
            var exam = await _db.Exams
                .Include(e => e.Course)
                    .ThenInclude(c => c!.Instructor)
                        .ThenInclude(i => i!.User)
                .Include(e => e.Questions.OrderBy(q => q.Order))
                    .ThenInclude(q => q.Options.OrderBy(o => o.Order))
                .Include(e => e.Attempts)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (exam == null)
            {
                TempData["Error"] = "الاختبار غير موجود";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Exam = exam;
            ViewBag.TotalAttempts = exam.Attempts.Count;
            ViewBag.PassedAttempts = exam.Attempts.Count(a => a.IsPassed);
            ViewBag.AverageScore = exam.Attempts.Any() ? exam.Attempts.Average(a => a.Percentage) : 0;
            ViewBag.PageTitle = exam.Title;
            return View();
        }

        public async Task<IActionResult> Create(int? courseId)
        {
            var courses = await _db.Courses
                .Where(c => !c.IsDeleted)
                .OrderBy(c => c.Title)
                .ToListAsync();
            
            ViewBag.Courses = new SelectList(courses, "Id", "Title", courseId);
            ViewBag.ExamTypes = new SelectList(Enum.GetValues<ExamType>().Select(e => new { Value = (int)e, Text = GetExamTypeText(e) }), "Value", "Text");
            ViewBag.PageTitle = "إضافة اختبار جديد";
            return View(new Exam { DurationMinutes = 60, PassingScore = 60, MaxAttempts = 3 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Exam model)
        {
            if (!ModelState.IsValid)
            {
                var courses = await _db.Courses.Where(c => !c.IsDeleted).OrderBy(c => c.Title).ToListAsync();
                ViewBag.Courses = new SelectList(courses, "Id", "Title", model.CourseId);
                ViewBag.ExamTypes = new SelectList(Enum.GetValues<ExamType>().Select(e => new { Value = (int)e, Text = GetExamTypeText(e) }), "Value", "Text", (int)model.Type);
                return View(model);
            }

            try
            {
                model.CreatedAt = DateTime.UtcNow;
                _db.Exams.Add(model);
                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إنشاء الاختبار بنجاح";
                return RedirectToAction(nameof(Details), new { id = model.Id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
                var courses = await _db.Courses.Where(c => !c.IsDeleted).OrderBy(c => c.Title).ToListAsync();
                ViewBag.Courses = new SelectList(courses, "Id", "Title", model.CourseId);
                ViewBag.ExamTypes = new SelectList(Enum.GetValues<ExamType>().Select(e => new { Value = (int)e, Text = GetExamTypeText(e) }), "Value", "Text", (int)model.Type);
                return View(model);
            }
        }

        public async Task<IActionResult> Edit(int id)
        {
            var exam = await _db.Exams.FindAsync(id);
            if (exam == null)
            {
                TempData["Error"] = "الاختبار غير موجود";
                return RedirectToAction(nameof(Index));
            }

            var courses = await _db.Courses.Where(c => !c.IsDeleted).OrderBy(c => c.Title).ToListAsync();
            ViewBag.Courses = new SelectList(courses, "Id", "Title", exam.CourseId);
            ViewBag.ExamTypes = new SelectList(Enum.GetValues<ExamType>().Select(e => new { Value = (int)e, Text = GetExamTypeText(e) }), "Value", "Text", (int)exam.Type);
            ViewBag.PageTitle = $"تعديل الاختبار: {exam.Title}";
            return View(exam);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Exam model)
        {
            if (id != model.Id)
            {
                TempData["Error"] = "معرف الاختبار غير متطابق";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                var courses = await _db.Courses.Where(c => !c.IsDeleted).OrderBy(c => c.Title).ToListAsync();
                ViewBag.Courses = new SelectList(courses, "Id", "Title", model.CourseId);
                ViewBag.ExamTypes = new SelectList(Enum.GetValues<ExamType>().Select(e => new { Value = (int)e, Text = GetExamTypeText(e) }), "Value", "Text", (int)model.Type);
                return View(model);
            }

            try
            {
                var existing = await _db.Exams.FindAsync(id);
                if (existing == null)
                {
                    TempData["Error"] = "الاختبار غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                existing.Title = model.Title;
                existing.Description = model.Description;
                existing.CourseId = model.CourseId;
                existing.ModuleId = model.ModuleId;
                existing.Type = model.Type;
                existing.DurationMinutes = model.DurationMinutes;
                existing.PassingScore = model.PassingScore;
                existing.MaxAttempts = model.MaxAttempts;
                existing.ShuffleQuestions = model.ShuffleQuestions;
                existing.ShuffleOptions = model.ShuffleOptions;
                existing.ShowResultsImmediately = model.ShowResultsImmediately;
                existing.ShowCorrectAnswers = model.ShowCorrectAnswers;
                existing.AvailableFrom = model.AvailableFrom;
                existing.AvailableUntil = model.AvailableUntil;
                existing.IsPublished = model.IsPublished;
                existing.RequireProctoring = model.RequireProctoring;
                existing.Instructions = model.Instructions;
                existing.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تحديث الاختبار بنجاح";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
                var courses = await _db.Courses.Where(c => !c.IsDeleted).OrderBy(c => c.Title).ToListAsync();
                ViewBag.Courses = new SelectList(courses, "Id", "Title", model.CourseId);
                ViewBag.ExamTypes = new SelectList(Enum.GetValues<ExamType>().Select(e => new { Value = (int)e, Text = GetExamTypeText(e) }), "Value", "Text", (int)model.Type);
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var exam = await _db.Exams.FindAsync(id);
            if (exam == null)
            {
                TempData["Error"] = "الاختبار غير موجود";
                return RedirectToAction(nameof(Index));
            }

            _db.Exams.Remove(exam);
            await _db.SaveChangesAsync();

            TempData["Success"] = "تم حذف الاختبار بنجاح";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> ManageQuestions(int examId)
        {
            var exam = await _db.Exams
                .Include(e => e.Course)
                .Include(e => e.Questions.OrderBy(q => q.Order))
                    .ThenInclude(q => q.Options.OrderBy(o => o.Order))
                .FirstOrDefaultAsync(e => e.Id == examId);

            if (exam == null)
            {
                TempData["Error"] = "الاختبار غير موجود";
                return RedirectToAction(nameof(Index));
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
            try
            {
                var exam = await _db.Exams
                    .Include(e => e.Questions)
                    .FirstOrDefaultAsync(e => e.Id == examId);

                if (exam == null)
                {
                    TempData["Error"] = "الاختبار غير موجود";
                    return RedirectToAction(nameof(ManageQuestions), new { examId });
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
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(ManageQuestions), new { examId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditQuestion(int id, int examId, string questionText, int marks, int order, int questionType, string[]? optionTexts, bool[]? isCorrect, string? correctAnswer)
        {
            try
            {
                var question = await _db.ExamQuestions
                    .Include(q => q.Exam)
                    .Include(q => q.Options)
                    .FirstOrDefaultAsync(q => q.Id == id);

                if (question == null)
                {
                    TempData["Error"] = "السؤال غير موجود";
                    return RedirectToAction(nameof(ManageQuestions), new { examId });
                }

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
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(ManageQuestions), new { examId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteQuestion(int id, int examId)
        {
            try
            {
                var question = await _db.ExamQuestions
                    .Include(q => q.Exam)
                    .FirstOrDefaultAsync(q => q.Id == id);

                if (question == null)
                {
                    TempData["Error"] = "السؤال غير موجود";
                    return RedirectToAction(nameof(ManageQuestions), new { examId });
                }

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
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(ManageQuestions), new { examId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCorrectAnswer(int questionId, int optionId)
        {
            ExamQuestion? question = null;
            try
            {
                question = await _db.ExamQuestions
                    .Include(q => q.Options)
                    .FirstOrDefaultAsync(q => q.Id == questionId);

                if (question == null)
                {
                    TempData["Error"] = "السؤال غير موجود";
                    return RedirectToAction(nameof(Index));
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

            return RedirectToAction(nameof(ManageQuestions), new { examId = question?.ExamId });
        }

        private static string GetExamTypeText(ExamType type) => type switch
        {
            ExamType.Quiz => "اختبار قصير",
            ExamType.Midterm => "نصفي",
            ExamType.Final => "نهائي",
            ExamType.Assignment => "واجب",
            ExamType.Practice => "تدريبي",
            ExamType.Certification => "شهادة",
            _ => type.ToString()
        };
    }
}
