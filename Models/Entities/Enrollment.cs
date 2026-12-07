using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Enrollment : BaseEntity
    {
        [Required]
        public int StudentId { get; set; }

        [ForeignKey(nameof(StudentId))]
        public virtual ApplicationUser Student { get; set; } = null!;

        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course Course { get; set; } = null!;

        public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Pending;

        public EnrollmentSource Source { get; set; } = EnrollmentSource.Web;

        [Column(TypeName = "decimal(18,2)")]
        public decimal PaidAmount { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; } = 0;

        public int? PaymentId { get; set; }

        public DateTime? EnrolledAt { get; set; } = DateTime.UtcNow;

        public DateTime? StartedAt { get; set; }

        public DateTime? CompletedAt { get; set; }

        public DateTime? ExpiresAt { get; set; }

        public int ProgressPercentage { get; set; } = 0;

        public int CompletedLessonsCount { get; set; } = 0;

        public int TotalLessonsCount { get; set; } = 0;

        public TimeSpan TotalWatchTime { get; set; } = TimeSpan.Zero;

        public string? Notes { get; set; }

        public virtual ICollection<LessonProgress> LessonProgresses { get; set; } = new List<LessonProgress>();
        public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
        public virtual ICollection<ExamAttempt> ExamAttempts { get; set; } = new List<ExamAttempt>();
        public virtual ICollection<Certificate> Certificates { get; set; } = new List<Certificate>();
    }

    public enum EnrollmentStatus
    {
        Pending = 1,
        Active = 2,
        Completed = 3,
        Cancelled = 4,
        Expired = 5,
        Suspended = 6,
        Refunded = 7
    }

    public enum EnrollmentSource
    {
        Web = 1,
        Mobile = 2,
        Admin = 3,
        Api = 4,
        Import = 5
    }
}