using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Notification : BaseEntity
    {
        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public NotificationType Type { get; set; } = NotificationType.Info;

        public NotificationPriority Priority { get; set; } = NotificationPriority.Normal;

        [MaxLength(500)]
        public string? ActionUrl { get; set; }

        [MaxLength(100)]
        public string? ActionText { get; set; }

        [MaxLength(100)]
        public string? ReferenceId { get; set; }

        public string? ReferenceType { get; set; }

        public bool IsRead { get; set; } = false;

        public DateTime? ReadAt { get; set; }

        public bool IsSent { get; set; } = false;

        public DateTime? SentAt { get; set; }

        public string? Metadata { get; set; }
    }

    public class Announcement : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string Content { get; set; } = string.Empty;

        public int? CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course? Course { get; set; }

        public int? AuthorId { get; set; }

        [ForeignKey(nameof(AuthorId))]
        public virtual ApplicationUser? Author { get; set; }

        public AnnouncementType Type { get; set; } = AnnouncementType.General;

        public AnnouncementPriority Priority { get; set; } = AnnouncementPriority.Normal;

        public DateTime? PublishAt { get; set; }

        public DateTime? ExpireAt { get; set; }

        public bool IsPublished { get; set; } = false;

        public bool SendNotification { get; set; } = true;

        public bool SendEmail { get; set; } = false;

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        public virtual ICollection<AnnouncementRead> Reads { get; set; } = new List<AnnouncementRead>();
    }

    public class AnnouncementRead : BaseEntity
    {
        [Required]
        public int AnnouncementId { get; set; }

        [ForeignKey(nameof(AnnouncementId))]
        public virtual Announcement Announcement { get; set; } = null!;

        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        public DateTime ReadAt { get; set; } = DateTime.UtcNow;
    }

    public class CourseReview : BaseEntity
    {
        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course Course { get; set; } = null!;

        [Required]
        public int StudentId { get; set; }

        [ForeignKey(nameof(StudentId))]
        public virtual ApplicationUser Student { get; set; } = null!;

        public int? EnrollmentId { get; set; }

        [ForeignKey(nameof(EnrollmentId))]
        public virtual Enrollment? Enrollment { get; set; }

        [Range(1, 5)]
        public int Rating { get; set; } = 5;

        [MaxLength(1000)]
        public string? Comment { get; set; }

        public bool IsApproved { get; set; } = true;

        public bool IsAnonymous { get; set; } = false;

        public int HelpfulCount { get; set; } = 0;

        public int? ParentReviewId { get; set; }

        [ForeignKey(nameof(ParentReviewId))]
        public virtual CourseReview? ParentReview { get; set; }

        public virtual ICollection<CourseReview> Replies { get; set; } = new List<CourseReview>();
    }

    public enum NotificationType
    {
        Info = 1,
        Success = 2,
        Warning = 3,
        Error = 4,
        Course = 5,
        Payment = 6,
        Exam = 7,
        Attendance = 8,
        Certificate = 9,
        Announcement = 10,
        System = 11
    }

    public enum NotificationPriority
    {
        Low = 1,
        Normal = 2,
        High = 3,
        Urgent = 4
    }

    public enum AnnouncementType
    {
        General = 1,
        Course = 2,
        Exam = 3,
        Schedule = 4,
        Maintenance = 5,
        Feature = 6,
        Policy = 7
    }

    public enum AnnouncementPriority
    {
        Low = 1,
        Normal = 2,
        High = 3,
        Critical = 4
    }
}