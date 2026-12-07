using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class AssignmentSubmission : BaseEntity
    {
        [Required]
        public int AssignmentId { get; set; }

        [ForeignKey(nameof(AssignmentId))]
        public virtual Assignment Assignment { get; set; } = null!;

        [Required]
        public int StudentId { get; set; }

        [ForeignKey(nameof(StudentId))]
        public virtual StudentProfile Student { get; set; } = null!;

        [MaxLength(500)]
        public string? FileUrl { get; set; }

        public string? Notes { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? Score { get; set; }

        public string? Feedback { get; set; }

        public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

        public DateTime? GradedAt { get; set; }

        public int? GradedByInstructorId { get; set; }

        [ForeignKey(nameof(GradedByInstructorId))]
        public virtual InstructorProfile? GradedByInstructor { get; set; }

        public bool IsLate { get; set; } = false;
    }
}
