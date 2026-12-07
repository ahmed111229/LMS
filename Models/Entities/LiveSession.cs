using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class LiveSession : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course Course { get; set; } = null!;

        public int? InstructorId { get; set; }

        [ForeignKey(nameof(InstructorId))]
        public virtual InstructorProfile? Instructor { get; set; }

        public int? SupervisorId { get; set; }

        [ForeignKey(nameof(SupervisorId))]
        public virtual SupervisorProfile? Supervisor { get; set; }

        public int? ScheduleId { get; set; }

        [ForeignKey(nameof(ScheduleId))]
        public virtual CourseSchedule? Schedule { get; set; }

        [Required]
        public DateTime ScheduledStartTime { get; set; }

        [Required]
        public DateTime ScheduledEndTime { get; set; }

        public DateTime? ActualStartTime { get; set; }

        public DateTime? ActualEndTime { get; set; }

        [MaxLength(500)]
        public string? MeetingUrl { get; set; }

        [MaxLength(500)]
        public string? RecordingUrl { get; set; }

        [MaxLength(100)]
        public string? MeetingId { get; set; }

        [MaxLength(100)]
        public string? MeetingPassword { get; set; }

        public LiveSessionStatus Status { get; set; } = LiveSessionStatus.Scheduled;

        public int MaxAttendees { get; set; } = 0;

        public bool IsRecorded { get; set; } = true;

        public bool AllowChat { get; set; } = true;

        public bool AllowScreenShare { get; set; } = true;

        public bool IsNative { get; set; } = true;

        public string? Notes { get; set; }

        public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
        public virtual ICollection<SessionChat> Chats { get; set; } = new List<SessionChat>();
    }

    public enum LiveSessionStatus
    {
        Scheduled = 1,
        Live = 2,
        Completed = 3,
        Cancelled = 4,
        Recording = 5
    }
}