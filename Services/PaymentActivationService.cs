using LMS.Data;
using LMS.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace LMS.Services
{
    public sealed record PaymentActivationResult(bool Success, string Message, PaymentStatus Status);

    /// <summary>
    /// Single place that turns a payment into an active enrollment/subscription.
    /// Used by both the admin approval action and verified gateway webhooks so
    /// they cannot drift apart.
    /// </summary>
    public interface IPaymentActivationService
    {
        Task<PaymentActivationResult> ActivateAsync(int paymentId, CancellationToken cancellationToken = default);
    }

    public sealed class PaymentActivationService : IPaymentActivationService
    {
        private readonly ApplicationDbContext _db;
        private readonly IAuditLogger _audit;
        private readonly ILogger<PaymentActivationService> _logger;

        public PaymentActivationService(
            ApplicationDbContext db,
            IAuditLogger audit,
            ILogger<PaymentActivationService> logger)
        {
            _db = db;
            _audit = audit;
            _logger = logger;
        }

        public async Task<PaymentActivationResult> ActivateAsync(int paymentId, CancellationToken cancellationToken = default)
        {
            var payment = await _db.Payments
                .Include(p => p.Enrollment)
                .Include(p => p.Subscription)
                .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

            if (payment == null)
                return new PaymentActivationResult(false, "الدفعة غير موجودة", PaymentStatus.Failed);

            if (payment.Status == PaymentStatus.Completed)
                return new PaymentActivationResult(true, "الدفعة مؤكدة بالفعل", payment.Status);

            if (payment.Status is not (PaymentStatus.Pending or PaymentStatus.Processing))
                return new PaymentActivationResult(false, "لا يمكن تفعيل دفع بهذه الحالة", payment.Status);

            payment.Status = PaymentStatus.Completed;
            payment.PaidAt = DateTime.UtcNow;

            if (payment.Enrollment != null)
            {
                payment.Enrollment.Status = EnrollmentStatus.Active;
                payment.Enrollment.EnrolledAt = DateTime.UtcNow;
                payment.Enrollment.PaidAmount = payment.NetAmount;
            }
            else if (payment.Subscription != null)
            {
                var existingSub = await _db.UserSubscriptions
                    .FirstOrDefaultAsync(s => s.UserId == payment.UserId && s.IsActive, cancellationToken);
                if (existingSub != null)
                {
                    existingSub.IsActive = false;
                    existingSub.CancelledAt = DateTime.UtcNow;
                    existingSub.CancellationReason = "تم تجديد الاشتراك";
                }

                _db.UserSubscriptions.Add(new UserSubscription
                {
                    UserId = payment.UserId,
                    SubscriptionId = payment.SubscriptionId!.Value,
                    StartDate = DateTime.UtcNow,
                    EndDate = DateTime.UtcNow.AddDays(payment.Subscription.DurationDays),
                    IsActive = true,
                    PaymentId = payment.Id,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Payment {PaymentId} activated, user {UserId}", payment.Id, payment.UserId);
            _audit.Log("Payment.Activated", $"Payment:{payment.Id}", $"User:{payment.UserId} Amount:{payment.NetAmount}");

            return new PaymentActivationResult(true, "تم تأكيد الدفع وتفعيل الاشتراك", PaymentStatus.Completed);
        }
    }
}
