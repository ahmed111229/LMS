using FluentValidation;
using LMS.Models.Entities;

namespace LMS.Validation
{
    public class CourseValidator : AbstractValidator<Course>
    {
        public CourseValidator()
        {
            RuleFor(x => x.Title)
                .NotEmpty().WithMessage("عنوان الدورة مطلوب")
                .MaximumLength(200).WithMessage("العنوان لا يزيد عن 200 حرف");

            RuleFor(x => x.Code)
                .MaximumLength(100).WithMessage("كود الدورة لا يزيد عن 100 حرف");

            RuleFor(x => x.Description)
                .NotEmpty().WithMessage("وصف الدورة مطلوب");

            RuleFor(x => x.Price)
                .GreaterThanOrEqualTo(0).WithMessage("السعر لا يكون سالباً")
                .LessThanOrEqualTo(999999).WithMessage("السعر لا يزيد عن 999,999");

            RuleFor(x => x.DiscountPrice)
                .GreaterThanOrEqualTo(0).WithMessage("سعر الخصم لا يكون سالباً")
                .LessThanOrEqualTo(x => x.Price).WithMessage("سعر الخصم لا يتجاوز السعر الأصلي")
                .When(x => x.DiscountPrice.HasValue);

            RuleFor(x => x.DiscountStartDate)
                .LessThan(x => x.DiscountEndDate).WithMessage("تاريخ بداية الخصم قبل تاريخ النهاية")
                .When(x => x.DiscountStartDate.HasValue && x.DiscountEndDate.HasValue);

            RuleFor(x => x.DurationHours)
                .GreaterThanOrEqualTo(0).WithMessage("المدة لا تكون سالبة");

            RuleFor(x => x.MaxStudents)
                .GreaterThanOrEqualTo(0).WithMessage("الحد الأقصى للطلاب لا يكون سالباً");

            RuleFor(x => x.ThumbnailUrl)
                .MaximumLength(500).WithMessage("رابط الصورة المصغرة طويل جداً")
                .When(x => !string.IsNullOrEmpty(x.ThumbnailUrl));

            RuleFor(x => x.Requirements)
                .MaximumLength(1000).WithMessage("المتطلبات لا تزيد عن 1000 حرف")
                .When(x => !string.IsNullOrEmpty(x.Requirements));

            RuleFor(x => x.LearningOutcomes)
                .MaximumLength(1000).WithMessage("المخرجات لا تزيد عن 1000 حرف")
                .When(x => !string.IsNullOrEmpty(x.LearningOutcomes));
        }
    }
}
