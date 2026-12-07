using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Exam : BaseEntity
    {
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course? Course { get; set; }

        public int? ModuleId { get; set; }

        [ForeignKey(nameof(ModuleId))]
        public virtual CourseModule? Module { get; set; }

        public ExamType Type { get; set; } = ExamType.Quiz;

        public int DurationMinutes { get; set; } = 60;

        public int PassingScore { get; set; } = 60;

        public int MaxAttempts { get; set; } = 3;

        public int QuestionsCount { get; set; } = 0;

        public int TotalMarks { get; set; } = 0;

        public bool ShuffleQuestions { get; set; } = true;

        public bool ShuffleOptions { get; set; } = true;

        public bool ShowResultsImmediately { get; set; } = true;

        public bool ShowCorrectAnswers { get; set; } = false;

        public DateTime? AvailableFrom { get; set; }

        public DateTime? AvailableUntil { get; set; }

        public bool IsPublished { get; set; } = false;

        public bool RequireProctoring { get; set; } = false;

        public string? Instructions { get; set; }

        public virtual ICollection<ExamQuestion> Questions { get; set; } = new List<ExamQuestion>();
        public virtual ICollection<ExamAttempt> Attempts { get; set; } = new List<ExamAttempt>();
    }

    public class ExamQuestion : BaseEntity
    {
        [Required]
        public int ExamId { get; set; }

        [ForeignKey(nameof(ExamId))]
        public virtual Exam Exam { get; set; } = null!;

        [Required]
        public string QuestionText { get; set; } = string.Empty;

        public string? QuestionTextEn { get; set; }

        public string? Explanation { get; set; }

        public QuestionType Type { get; set; } = QuestionType.MultipleChoice;

        public int Marks { get; set; } = 1;

        public int Order { get; set; } = 0;

        public int DifficultyLevel { get; set; } = 1;

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        public virtual ICollection<ExamOption> Options { get; set; } = new List<ExamOption>();
        public virtual ICollection<ExamAnswer> Answers { get; set; } = new List<ExamAnswer>();
    }

    public class ExamOption : BaseEntity
    {
        [Required]
        public int QuestionId { get; set; }

        [ForeignKey(nameof(QuestionId))]
        public virtual ExamQuestion Question { get; set; } = null!;

        [Required]
        public string OptionText { get; set; } = string.Empty;

        public string? OptionTextEn { get; set; }

        public bool IsCorrect { get; set; } = false;

        public int Order { get; set; } = 0;

        [MaxLength(500)]
        public string? ImageUrl { get; set; }
    }

    public class ExamAttempt : BaseEntity
    {
        [Required]
        public int ExamId { get; set; }

        [ForeignKey(nameof(ExamId))]
        public virtual Exam Exam { get; set; } = null!;

        [Required]
        public int StudentId { get; set; }

        [ForeignKey(nameof(StudentId))]
        public virtual ApplicationUser Student { get; set; } = null!;

        public int? EnrollmentId { get; set; }

        [ForeignKey(nameof(EnrollmentId))]
        public virtual Enrollment? Enrollment { get; set; }

        public int AttemptNumber { get; set; } = 1;

        public ExamAttemptStatus Status { get; set; } = ExamAttemptStatus.InProgress;

        public DateTime StartedAt { get; set; } = DateTime.UtcNow;

        public DateTime? SubmittedAt { get; set; }

        public DateTime? GradedAt { get; set; }

        public int TimeSpentMinutes { get; set; } = 0;

        public int ObtainedMarks { get; set; } = 0;

        public int TotalMarks { get; set; } = 0;

        public double Percentage { get; set; } = 0;

        public bool IsPassed { get; set; } = false;

        public string? Feedback { get; set; }

        public int? GradedById { get; set; }

        [ForeignKey(nameof(GradedById))]
        public virtual ApplicationUser? GradedBy { get; set; }

        public virtual ICollection<ExamAnswer> Answers { get; set; } = new List<ExamAnswer>();
    }

    public class ExamAnswer : BaseEntity
    {
        [Required]
        public int AttemptId { get; set; }

        [ForeignKey(nameof(AttemptId))]
        public virtual ExamAttempt Attempt { get; set; } = null!;

        [Required]
        public int QuestionId { get; set; }

        [ForeignKey(nameof(QuestionId))]
        public virtual ExamQuestion Question { get; set; } = null!;

        public int? SelectedOptionId { get; set; }

        [ForeignKey(nameof(SelectedOptionId))]
        public virtual ExamOption? SelectedOption { get; set; }

        public string? TextAnswer { get; set; }

        public bool IsCorrect { get; set; } = false;

        public int MarksObtained { get; set; } = 0;

        public string? Feedback { get; set; }
    }

    public enum ExamType
    {
        Quiz = 1,
        Midterm = 2,
        Final = 3,
        Assignment = 4,
        Practice = 5,
        Certification = 6
    }

    public enum QuestionType
    {
        MultipleChoice = 1,
        TrueFalse = 2,
        ShortAnswer = 3,
        Essay = 4,
        FillInTheBlank = 5,
        Matching = 6,
        Ordering = 7
    }

    public enum ExamAttemptStatus
    {
        InProgress = 1,
        Submitted = 2,
        Graded = 3,
        Expired = 4,
        Cancelled = 5
    }
}