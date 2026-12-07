using FluentValidation;
using LMS.Models.Entities;

namespace LMS.Validation
{
    public class AssignmentValidator : AbstractValidator<Assignment>
    {
        public AssignmentValidator()
        {
            RuleFor(x => x.Title)
                .NotEmpty().WithMessage("عنوان الواجب مطلوب")
                .MaximumLength(200).WithMessage("العنوان لا يزيد عن 200 حرف");

            RuleFor(x => x.CourseId)
                .GreaterThan(0).WithMessage("يجب تحديد الدورة");

            RuleFor(x => x.MaxScore)
                .GreaterThan(0).WithMessage("الدرجة القصوى يجب أن تكون أكبر من صفر")
                .LessThanOrEqualTo(1000).WithMessage("الدرجة القصوى لا تزيد عن 1000");

            RuleFor(x => x.DueDate)
                .GreaterThan(DateTime.UtcNow).WithMessage("موعد التسليم يجب أن يكون في المستقبل")
                .When(x => x.DueDate.HasValue);

            RuleFor(x => x.Description)
                .MaximumLength(5000).WithMessage("الوصف لا يزيد عن 5000 حرف")
                .When(x => !string.IsNullOrEmpty(x.Description));
        }
    }
}
