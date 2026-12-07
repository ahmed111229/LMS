using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class CourseModule : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? TitleEn { get; set; }

        public string? Description { get; set; }

        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course Course { get; set; } = null!;

        public int Order { get; set; } = 0;

        public int EstimatedDurationMinutes { get; set; } = 0;

        public bool IsFree { get; set; } = false;

        public bool IsPublished { get; set; } = true;

        public virtual ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
    }
}