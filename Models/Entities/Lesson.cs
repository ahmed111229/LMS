using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Lesson : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? TitleEn { get; set; }

        public string? Description { get; set; }

        [Required]
        public int ModuleId { get; set; }

        [ForeignKey(nameof(ModuleId))]
        public virtual CourseModule Module { get; set; } = null!;

        public int Order { get; set; } = 0;

        public LessonType Type { get; set; } = LessonType.Video;

        [MaxLength(1000)]
        public string? VideoUrl { get; set; }

        [MaxLength(1000)]
        public string? VideoProvider { get; set; }

        public int VideoDurationSeconds { get; set; } = 0;

        public string? Content { get; set; }

        [MaxLength(500)]
        public string? AttachmentUrl { get; set; }

        public bool IsFree { get; set; } = false;

        public bool IsPublished { get; set; } = true;

        public bool IsRequired { get; set; } = true;

        public int EstimatedDurationMinutes { get; set; } = 0;

        public virtual ICollection<LessonProgress> LessonProgresses { get; set; } = new List<LessonProgress>();
        public virtual ICollection<LessonMaterial> Materials { get; set; } = new List<LessonMaterial>();
    }

    public enum LessonType
    {
        Video = 1,
        Text = 2,
        Audio = 3,
        Document = 4,
        Quiz = 5,
        Assignment = 6,
        Live = 7
    }
}