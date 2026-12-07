using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class SupervisorProfile : BaseEntity
    {
        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        [MaxLength(50)]
        public string? SupervisorCode { get; set; }

        [MaxLength(200)]
        public string? Title { get; set; }

        [MaxLength(500)]
        public string? Bio { get; set; }

        public DateTime? HireDate { get; set; }

        public bool IsActive { get; set; } = true;

        public virtual ICollection<CourseSupervisor> CourseAssignments { get; set; } = new List<CourseSupervisor>();
        public virtual ICollection<LiveSession> LiveSessions { get; set; } = new List<LiveSession>();
    }
}
