using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class CourseMaterial : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course Course { get; set; } = null!;

        [MaxLength(500)]
        public string FileUrl { get; set; } = string.Empty;

        [MaxLength(100)]
        public string FileName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string FileExtension { get; set; } = string.Empty;

        public long FileSizeBytes { get; set; } = 0;

        public MaterialType Type { get; set; } = MaterialType.Document;

        public int DownloadCount { get; set; } = 0;

        public bool IsPublic { get; set; } = false;

        public int? ModuleId { get; set; }

        [ForeignKey(nameof(ModuleId))]
        public virtual CourseModule? Module { get; set; }
    }

    public class LessonMaterial : BaseEntity
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required]
        public int LessonId { get; set; }

        [ForeignKey(nameof(LessonId))]
        public virtual Lesson Lesson { get; set; } = null!;

        [MaxLength(500)]
        public string FileUrl { get; set; } = string.Empty;

        [MaxLength(100)]
        public string FileName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string FileExtension { get; set; } = string.Empty;

        public long FileSizeBytes { get; set; } = 0;

        public MaterialType Type { get; set; } = MaterialType.Document;

        public int Order { get; set; } = 0;
    }

    public enum MaterialType
    {
        Document = 1,
        Video = 2,
        Audio = 3,
        Image = 4,
        Archive = 5,
        Code = 6,
        Other = 7
    }
}