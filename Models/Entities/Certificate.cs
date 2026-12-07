using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Certificate : BaseEntity
    {
        [Required]
        [MaxLength(100)]
        public string CertificateNumber { get; set; } = string.Empty;

        [Required]
        public int StudentId { get; set; }

        [ForeignKey(nameof(StudentId))]
        public virtual ApplicationUser Student { get; set; } = null!;

        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public virtual Course Course { get; set; } = null!;

        public int? EnrollmentId { get; set; }

        [ForeignKey(nameof(EnrollmentId))]
        public virtual Enrollment? Enrollment { get; set; }

        [MaxLength(500)]
        public string? TemplateUrl { get; set; }

        [MaxLength(500)]
        public string? GeneratedPdfUrl { get; set; }

        [MaxLength(500)]
        public string? QrCodeUrl { get; set; }

        public DateTime IssuedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ExpiresAt { get; set; }

        public CertificateStatus Status { get; set; } = CertificateStatus.Valid;

        [MaxLength(100)]
        public string? VerificationCode { get; set; }

        public int? IssuedById { get; set; }

        [ForeignKey(nameof(IssuedById))]
        public virtual ApplicationUser? IssuedBy { get; set; }

        public string? Notes { get; set; }
    }

    public enum CertificateStatus
    {
        Valid = 1,
        Revoked = 2,
        Expired = 3,
        Pending = 4
    }
}