using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class SiteSettings : BaseEntity
    {
        [MaxLength(200)]
        public string SiteNameAr { get; set; } = "منصة التعلم الرقمية";

        [MaxLength(200)]
        public string? SiteNameEn { get; set; } = "LMS Platform";

        [MaxLength(1000)]
        public string? SiteDescription { get; set; }

        [MaxLength(200)]
        public string? ContactEmail { get; set; }

        [MaxLength(50)]
        public string? ContactPhone { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(500)]
        public string? FacebookUrl { get; set; }

        [MaxLength(500)]
        public string? TwitterUrl { get; set; }

        [MaxLength(500)]
        public string? LinkedInUrl { get; set; }

        [MaxLength(500)]
        public string? LogoUrl { get; set; }

        [MaxLength(500)]
        public string? FaviconUrl { get; set; }

        public bool IsRegistrationOpen { get; set; } = true;

        public bool IsMaintenanceMode { get; set; } = false;
    }

    public class PaymentSettings : BaseEntity
    {
        [MaxLength(50)]
        public string? InstapayAccount { get; set; }

        [MaxLength(200)]
        public string? InstapayAccountName { get; set; }

        [MaxLength(50)]
        public string? VodafoneCashPhone { get; set; }

        [MaxLength(100)]
        public string? FawryMerchantCode { get; set; }

        public string? FawrySecurityKey { get; set; }

        public string? PaymobApiKey { get; set; }

        [MaxLength(100)]
        public string? PaymobIframeId { get; set; }

        [MaxLength(200)]
        public string? StripePublishableKey { get; set; }

        public string? StripeSecretKey { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal PlatformFee { get; set; } = 10;

        [Column(TypeName = "decimal(18,2)")]
        public decimal MinWithdrawal { get; set; } = 500;
    }

    public class EmailSettings : BaseEntity
    {
        [MaxLength(200)]
        public string? SmtpHost { get; set; }

        public int SmtpPort { get; set; } = 587;

        [MaxLength(200)]
        public string? SmtpEmail { get; set; }

        public string? SmtpPassword { get; set; }

        public bool UseSsl { get; set; } = true;

        public bool UseDefaultCredentials { get; set; } = false;

        public bool SendWelcomeEmail { get; set; } = true;

        public bool SendEnrollmentEmail { get; set; } = true;

        public bool SendCertificateEmail { get; set; } = true;

        public bool SendPaymentEmail { get; set; } = true;
    }

    public class LocalizationSettings : BaseEntity
    {
        [MaxLength(10)]
        public string DefaultLanguage { get; set; } = "ar";

        [MaxLength(50)]
        public string Timezone { get; set; } = "Africa/Cairo";

        [MaxLength(10)]
        public string Direction { get; set; } = "rtl";

        [MaxLength(20)]
        public string DateFormat { get; set; } = "yyyy-MM-dd";

        [MaxLength(10)]
        public string TimeFormat { get; set; } = "24";

        [MaxLength(10)]
        public string Currency { get; set; } = "EGP";

        public bool EnableMultiLanguage { get; set; } = false;
    }
}