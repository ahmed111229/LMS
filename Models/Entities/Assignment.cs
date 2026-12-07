using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Assignment : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course Course { get; set; } = null!;

        public int? CreatedByInstructorId { get; set; }

        [ForeignKey(nameof(CreatedByInstructorId))]
        public virtual InstructorProfile? CreatedByInstructor { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal MaxScore { get; set; } = 100;

        public DateTime? DueDate { get; set; }

        [MaxLength(500)]
        public string? AttachmentUrl { get; set; }

        public bool IsPublished { get; set; } = true;

        public virtual ICollection<AssignmentSubmission> Submissions { get; set; } = new List<AssignmentSubmission>();
    }
}
