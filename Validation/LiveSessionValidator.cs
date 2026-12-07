using FluentValidation;
using LMS.Models.Entities;

namespace LMS.Validation
{
    public class LiveSessionValidator : AbstractValidator<LiveSession>
    {
        public LiveSessionValidator()
        {
            RuleFor(x => x.Title)
                .NotEmpty().WithMessage("عنوان الجلسة مطلوب")
                .MaximumLength(200).WithMessage("العنوان لا يزيد عن 200 حرف");

            RuleFor(x => x.CourseId)
                .GreaterThan(0).WithMessage("يجب تحديد الدورة");

            RuleFor(x => x.ScheduledStartTime)
                .GreaterThan(DateTime.UtcNow).WithMessage("وقت البداية يجب أن يكون في المستقبل");

            RuleFor(x => x.ScheduledEndTime)
                .GreaterThan(x => x.ScheduledStartTime).WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية");

            RuleFor(x => x.MaxAttendees)
                .GreaterThanOrEqualTo(0).WithMessage("الحد الأقصى للمشاركين لا يكون سالباً");

            RuleFor(x => x.MeetingUrl)
                .MaximumLength(500).WithMessage("رابط الاجتماع طويل جداً")
                .When(x => !string.IsNullOrEmpty(x.MeetingUrl));
        }
    }
}
