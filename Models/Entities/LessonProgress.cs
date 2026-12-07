using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class LessonProgress : BaseEntity
    {
        [Required]
        public int EnrollmentId { get; set; }

        [ForeignKey(nameof(EnrollmentId))]
        public virtual Enrollment Enrollment { get; set; } = null!;

        [Required]
        public int LessonId { get; set; }

        [ForeignKey(nameof(LessonId))]
        public virtual Lesson Lesson { get; set; } = null!;

        public LessonProgressStatus Status { get; set; } = LessonProgressStatus.NotStarted;

        public int WatchTimeSeconds { get; set; } = 0;

        public int LastPositionSeconds { get; set; } = 0;

        public DateTime? StartedAt { get; set; }

        public DateTime? CompletedAt { get; set; }

        public int AttemptCount { get; set; } = 0;

        public string? Notes { get; set; }
    }

    public enum LessonProgressStatus
    {
        NotStarted = 1,
        InProgress = 2,
        Completed = 3,
        Skipped = 4
    }
}