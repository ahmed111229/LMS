using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Course : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? TitleEn { get; set; }

        [MaxLength(100)]
        public string? Code { get; set; }

        [Required]
        public string Description { get; set; } = string.Empty;

        public string? DescriptionEn { get; set; }

        [MaxLength(500)]
        public string? ThumbnailUrl { get; set; }

        [MaxLength(500)]
        public string? PreviewVideoUrl { get; set; }

        public int CategoryId { get; set; }

        [ForeignKey(nameof(CategoryId))]
        public virtual Category? Category { get; set; }

        public int InstructorId { get; set; }

        [ForeignKey(nameof(InstructorId))]
        public virtual InstructorProfile? Instructor { get; set; }

        public int? CreatedByUserId { get; set; }

        [ForeignKey(nameof(CreatedByUserId))]
        public virtual ApplicationUser? CreatedByUser { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DiscountPrice { get; set; }

        public DateTime? DiscountStartDate { get; set; }

        public DateTime? DiscountEndDate { get; set; }

        public CourseLevel Level { get; set; } = CourseLevel.Beginner;

        public CourseType Type { get; set; } = CourseType.Recorded;

        public CourseStatus Status { get; set; } = CourseStatus.Draft;

        public int DurationHours { get; set; } = 0;

        public int MaxStudents { get; set; } = 0;

        public bool HasCertificate { get; set; } = true;

        public bool IsFeatured { get; set; } = false;

        public DateTime? PublishedAt { get; set; }

        public DateTime? StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        [MaxLength(1000)]
        public string? Requirements { get; set; }

        [MaxLength(1000)]
        public string? LearningOutcomes { get; set; }

        [MaxLength(1000)]
        public string? TargetAudience { get; set; }

        public virtual ICollection<CourseModule> Modules { get; set; } = new List<CourseModule>();
        public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
        public virtual ICollection<CourseSchedule> Schedules { get; set; } = new List<CourseSchedule>();
        public virtual ICollection<LiveSession> LiveSessions { get; set; } = new List<LiveSession>();
        public virtual ICollection<Exam> Exams { get; set; } = new List<Exam>();
        public virtual ICollection<CourseMaterial> Materials { get; set; } = new List<CourseMaterial>();
        public virtual ICollection<CourseReview> Reviews { get; set; } = new List<CourseReview>();
        public virtual ICollection<Certificate> Certificates { get; set; } = new List<Certificate>();
        public virtual ICollection<Announcement> Announcements { get; set; } = new List<Announcement>();
        public virtual ICollection<CourseSupervisor> Supervisors { get; set; } = new List<CourseSupervisor>();
    }

    public enum CourseLevel
    {
        Beginner = 1,
        Intermediate = 2,
        Advanced = 3,
        Expert = 4
    }

    public enum CourseType
    {
        Recorded = 1,
        Live = 2,
        Hybrid = 3
    }

    public enum CourseStatus
    {
        Draft = 1,
        PendingReview = 2,
        Published = 3,
        Archived = 4,
        Rejected = 5
    }
}