using FluentValidation;
using LMS.Models.ViewModels;

namespace LMS.Validation
{
    public class ManualPaymentViewModelValidator : AbstractValidator<ManualPaymentViewModel>
    {
        public ManualPaymentViewModelValidator()
        {
            RuleFor(x => x.UserId)
                .GreaterThan(0).WithMessage("المستخدم مطلوب");

            RuleFor(x => x.Amount)
                .GreaterThan(0).WithMessage("المبلغ يجب أن يكون أكبر من صفر")
                .LessThanOrEqualTo(999999).WithMessage("المبلغ لا يزيد عن 999,999");

            RuleFor(x => x.Method)
                .NotEmpty().WithMessage("طريقة الدفع مطلوبة")
                .Must(m => new[] { "Cash", "Instapay", "VodafoneCash", "Fawry", "Paymob", "Stripe", "PayPal", "BankTransfer" }
                    .Contains(m))
                .WithMessage("طريقة الدفع غير صحيحة");

            RuleFor(x => x.PaymentDate)
                .NotEmpty().WithMessage("تاريخ الدفع مطلوب")
                .LessThanOrEqualTo(DateTime.Today.AddDays(1)).WithMessage("تاريخ الدفع لا يمكن أن يكون في المستقبل");
        }
    }
}
