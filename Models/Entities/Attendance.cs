using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Attendance : BaseEntity
    {
        [Required]
        public int StudentId { get; set; }

        [ForeignKey(nameof(StudentId))]
        public virtual ApplicationUser Student { get; set; } = null!;

        [Required]
        public int LiveSessionId { get; set; }

        [ForeignKey(nameof(LiveSessionId))]
        public virtual LiveSession LiveSession { get; set; } = null!;

        public int? EnrollmentId { get; set; }

        [ForeignKey(nameof(EnrollmentId))]
        public virtual Enrollment? Enrollment { get; set; }

        public AttendanceStatus Status { get; set; } = AttendanceStatus.Absent;

        public DateTime? CheckInTime { get; set; }

        public DateTime? CheckOutTime { get; set; }

        public int DurationMinutes { get; set; } = 0;

        [MaxLength(50)]
        public string? IpAddress { get; set; }

        [MaxLength(500)]
        public string? DeviceInfo { get; set; }

        public string? Notes { get; set; }

        public bool IsExcused { get; set; } = false;

        [MaxLength(500)]
        public string? ExcuseReason { get; set; }
    }

    public class SessionChat : BaseEntity
    {
        [Required]
        public int LiveSessionId { get; set; }

        [ForeignKey(nameof(LiveSessionId))]
        public virtual LiveSession LiveSession { get; set; } = null!;

        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        [Required]
        public string Message { get; set; } = string.Empty;

        public ChatMessageType Type { get; set; } = ChatMessageType.Text;

        [MaxLength(500)]
        public string? FileUrl { get; set; }

        public int? ReplyToMessageId { get; set; }

        [ForeignKey(nameof(ReplyToMessageId))]
        public virtual SessionChat? ReplyToMessage { get; set; }
    }

    public enum AttendanceStatus
    {
        Absent = 1,
        Present = 2,
        Late = 3,
        LeftEarly = 4,
        Excused = 5
    }

    public enum ChatMessageType
    {
        Text = 1,
        File = 2,
        Image = 3,
        System = 4,
        Announcement = 5
    }
}