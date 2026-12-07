using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class StudentProfile : BaseEntity
    {
        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        [MaxLength(50)]
        public string? StudentCode { get; set; }

        [MaxLength(100)]
        public string? University { get; set; }

        [MaxLength(100)]
        public string? Major { get; set; }

        public int? AcademicYear { get; set; }

        [MaxLength(500)]
        public string? Bio { get; set; }

        public DateTime? EnrollmentDate { get; set; }

        public bool IsVerified { get; set; } = false;

        public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
        public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
        public virtual ICollection<ExamAttempt> ExamAttempts { get; set; } = new List<ExamAttempt>();
        public virtual ICollection<Certificate> Certificates { get; set; } = new List<Certificate>();
        public virtual ICollection<AssignmentSubmission> Submissions { get; set; } = new List<AssignmentSubmission>();
    }
}