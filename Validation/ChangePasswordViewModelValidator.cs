using FluentValidation;
using LMS.Models.ViewModels;

namespace LMS.Validation
{
    public class ChangePasswordViewModelValidator : AbstractValidator<ChangePasswordViewModel>
    {
        public ChangePasswordViewModelValidator()
        {
            RuleFor(x => x.CurrentPassword)
                .NotEmpty().WithMessage("كلمة المرور الحالية مطلوبة");

            RuleFor(x => x.NewPassword)
                .NotEmpty().WithMessage("كلمة المرور الجديدة مطلوبة")
                .MinimumLength(8).WithMessage("كلمة المرور الجديدة يجب أن تكون على الأقل 8 أحرف")
                .Matches("[A-Z]").WithMessage("كلمة المرور الجديدة يجب أن تحتوي على حرف كبير")
                .Matches("[a-z]").WithMessage("كلمة المرور الجديدة يجب أن تحتوي على حرف صغير")
                .Matches("[0-9]").WithMessage("كلمة المرور الجديدة يجب أن تحتوي على رقم")
                .Matches(@"[^a-zA-Z0-9]").WithMessage("كلمة المرور الجديدة يجب أن تحتوي على رمز خاص")
                .NotEqual(x => x.CurrentPassword).WithMessage("كلمة المرور الجديدة يجب أن تختلف عن الحالية");

            RuleFor(x => x.ConfirmNewPassword)
                .NotEmpty().WithMessage("تأكيد كلمة المرور مطلوب")
                .Equal(x => x.NewPassword).WithMessage("كلمة المرور غير متطابقة");
        }
    }
}
