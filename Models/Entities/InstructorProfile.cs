using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class InstructorProfile : BaseEntity
    {
        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        [MaxLength(50)]
        public string? InstructorCode { get; set; }

        [MaxLength(200)]
        public string? Title { get; set; }

        [MaxLength(500)]
        public string? Bio { get; set; }

        [MaxLength(1000)]
        public string? Qualifications { get; set; }

        [MaxLength(1000)]
        public string? Experience { get; set; }

        [MaxLength(500)]
        public string? LinkedInUrl { get; set; }

        [MaxLength(500)]
        public string? WebsiteUrl { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal HourlyRate { get; set; } = 0;

        public InstructorPayType PayType { get; set; } = InstructorPayType.Hourly;

        [Column(TypeName = "decimal(18,2)")]
        public decimal PayRate { get; set; } = 0;

        public bool IsVerified { get; set; } = false;

        public DateTime? HireDate { get; set; }

        public virtual ICollection<Course> Courses { get; set; } = new List<Course>();
        public virtual ICollection<LiveSession> LiveSessions { get; set; } = new List<LiveSession>();
    }

    public enum InstructorPayType
    {
        Hourly = 1,
        Percentage = 2
    }
}