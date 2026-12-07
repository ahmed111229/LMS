using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LMS.Models.Entities
{
    public class Payment : BaseEntity
    {
        [Required]
        [MaxLength(50)]
        public string PaymentNumber { get; set; } = string.Empty;

        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        public int? EnrollmentId { get; set; }

        [ForeignKey(nameof(EnrollmentId))]
        public virtual Enrollment? Enrollment { get; set; }

        public int? SubscriptionId { get; set; }

        [ForeignKey(nameof(SubscriptionId))]
        public virtual Subscription? Subscription { get; set; }

        public int? InstallmentId { get; set; }

        [ForeignKey(nameof(InstallmentId))]
        public virtual Installment? Installment { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal NetAmount { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal FeeAmount { get; set; } = 0;

        public string Currency { get; set; } = "EGP";

        public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

        public PaymentGateway Gateway { get; set; } = PaymentGateway.Manual;

        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        [MaxLength(100)]
        public string? TransactionId { get; set; }

        [MaxLength(100)]
        public string? GatewayTransactionId { get; set; }

        [MaxLength(500)]
        public string? GatewayResponse { get; set; }

        [MaxLength(500)]
        public string? CallbackUrl { get; set; }

        [MaxLength(500)]
        public string? CancelUrl { get; set; }

        [MaxLength(500)]
        public string? ReceiptUrl { get; set; }

        public DateTime? PaidAt { get; set; }

        public DateTime? ExpiresAt { get; set; }

        public DateTime? RefundedAt { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? RefundAmount { get; set; }

        public string? RefundReason { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        [MaxLength(50)]
        public string? IpAddress { get; set; }

        [MaxLength(500)]
        public string? UserAgent { get; set; }
    }

    public class Subscription : BaseEntity
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? NameEn { get; set; }

        public string? Description { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal MonthlyPrice { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal YearlyPrice { get; set; } = 0;

        public int DurationDays { get; set; } = 30;

        public SubscriptionType Type { get; set; } = SubscriptionType.Monthly;

        public int MaxCourses { get; set; } = 0;

        public bool IncludesLiveSessions { get; set; } = false;

        public bool IncludesCertificates { get; set; } = true;

        public bool IncludesDownloads { get; set; } = false;

        public int PrioritySupport { get; set; } = 0;

        public bool IsActive { get; set; } = true;

        public int DisplayOrder { get; set; } = 0;

        public virtual ICollection<SubscriptionFeature> Features { get; set; } = new List<SubscriptionFeature>();
        public virtual ICollection<UserSubscription> UserSubscriptions { get; set; } = new List<UserSubscription>();
    }

    public class SubscriptionFeature : BaseEntity
    {
        [Required]
        public int SubscriptionId { get; set; }

        [ForeignKey(nameof(SubscriptionId))]
        public virtual Subscription Subscription { get; set; } = null!;

        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public string? Icon { get; set; }

        public int DisplayOrder { get; set; } = 0;
    }

    public class UserSubscription : BaseEntity
    {
        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser User { get; set; } = null!;

        [Required]
        public int SubscriptionId { get; set; }

        [ForeignKey(nameof(SubscriptionId))]
        public virtual Subscription Subscription { get; set; } = null!;

        public DateTime StartDate { get; set; } = DateTime.UtcNow;

        public DateTime EndDate { get; set; }

        public bool IsActive { get; set; } = true;

        public bool AutoRenew { get; set; } = false;

        public int? PaymentId { get; set; }

        [ForeignKey(nameof(PaymentId))]
        public virtual Payment? Payment { get; set; }

        public DateTime? CancelledAt { get; set; }

        public string? CancellationReason { get; set; }
    }

    public class Installment : BaseEntity
    {
        [Required]
        public int PaymentId { get; set; }

        [ForeignKey(nameof(PaymentId))]
        public virtual Payment Payment { get; set; } = null!;

        public int InstallmentNumber { get; set; } = 1;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal PaidAmount { get; set; } = 0;

        public DateTime DueDate { get; set; }

        public DateTime? PaidAt { get; set; }

        public InstallmentStatus Status { get; set; } = InstallmentStatus.Pending;

        public int? PaidPaymentId { get; set; }

        [ForeignKey(nameof(PaidPaymentId))]
        public virtual Payment? PaidPayment { get; set; }

        public string? Notes { get; set; }
    }

    public enum PaymentMethod
    {
        Cash = 1,
        Card = 2,
        BankTransfer = 3,
        Wallet = 4,
        Installment = 5
    }

    public enum PaymentGateway
    {
        Manual = 1,
        Instapay = 2,
        VodafoneCash = 3,
        Fawry = 4,
        Paymob = 5,
        Stripe = 6,
        PayPal = 7,
        Other = 8
    }

    public enum PaymentStatus
    {
        Pending = 1,
        Processing = 2,
        Completed = 3,
        Failed = 4,
        Cancelled = 5,
        Refunded = 6,
        PartiallyRefunded = 7,
        Expired = 8
    }

    public enum SubscriptionType
    {
        Monthly = 1,
        Quarterly = 2,
        SemiAnnual = 3,
        Yearly = 4,
        Lifetime = 5
    }

    public enum InstallmentStatus
    {
        Pending = 1,
        Paid = 2,
        Overdue = 3,
        Cancelled = 4,
        PartiallyPaid = 5
    }
}