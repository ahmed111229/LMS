using System.ComponentModel.DataAnnotations;

namespace LMS.Models.ViewModels
{
    public class ManualPaymentViewModel
    {
        [Required(ErrorMessage = "المستخدم مطلوب")]
        [Display(Name = "المستخدم")]
        public int UserId { get; set; }

        [Required(ErrorMessage = "المبلغ مطلوب")]
        [Range(0.01, 999999, ErrorMessage = "المبلغ يجب أن يكون بين 0.01 و 999999")]
        [DataType(DataType.Currency)]
        [Display(Name = "المبلغ")]
        public decimal Amount { get; set; }

        [Required(ErrorMessage = "طريقة الدفع مطلوبة")]
        [Display(Name = "طريقة الدفع")]
        public string Method { get; set; } = "Cash";

        [MaxLength(500)]
        [Display(Name = "ملاحظات")]
        public string? Notes { get; set; }

        [Required(ErrorMessage = "تاريخ الدفع مطلوب")]
        [DataType(DataType.Date)]
        [Display(Name = "تاريخ الدفع")]
        public DateTime PaymentDate { get; set; } = DateTime.Today;
    }

    public class PaymentViewModel
    {
        public int EnrollmentId { get; set; }

        [Display(Name = "اسم الدورة")]
        public string CourseTitle { get; set; } = string.Empty;

        [Display(Name = "المبلغ")]
        public decimal Amount { get; set; }

        [Display(Name = "طريقة الدفع")]
        public string SelectedMethod { get; set; } = "2";

        [Display(Name = "حساب انستاباي")]
        public string? InstapayAccount { get; set; }

        [Display(Name = "رقم فودافون كاش")]
        public string? VodafonePhone { get; set; }
    }
}
