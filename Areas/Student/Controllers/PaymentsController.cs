using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using LMS.Models.ViewModels;

namespace LMS.Areas.Student.Controllers
{
    [Area("Student")]
    [Authorize(Roles = "Student")]
    public class PaymentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<PaymentsController> _logger;

        public PaymentsController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env,
            ILogger<PaymentsController> logger)
        {
            _db = db;
            _userManager = userManager;
            _env = env;
            _logger = logger;
        }

        private Task<string?> SaveFileAsync(IFormFile? file, string folder) =>
            FileUploadHelper.UploadOptionalFile(file, _env, folder);

        public async Task<IActionResult> Index()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var payments = await _db.Payments
                .Where(p => p.UserId == userId)
                .Include(p => p.Enrollment).ThenInclude(e => e!.Course)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            var installments = await _db.Installments
                .Include(i => i.Payment)
                .Where(i => i.Payment.UserId == userId)
                .OrderByDescending(i => i.DueDate)
                .ToListAsync();

            ViewBag.Payments = payments;
            ViewBag.Installments = installments;
            ViewBag.TotalPaid = payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.NetAmount);
            ViewBag.PendingAmount = payments.Where(p => p.Status == PaymentStatus.Pending).Sum(p => p.Amount);
            ViewBag.PageTitle = "مدفوعاتي";
            return View();
        }

        public async Task<IActionResult> UploadPaymentProof(int enrollmentId)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var enrollment = await _db.Enrollments
                .Include(e => e.Course)
                .FirstOrDefaultAsync(e => e.Id == enrollmentId && e.StudentId == userId);

            if (enrollment == null)
            {
                TempData["Error"] = "التسجيل غير موجود";
                return RedirectToAction("Index", "Dashboard", new { area = "Student" });
            }

            if (enrollment.Status == EnrollmentStatus.Active)
            {
                TempData["Error"] = "أنت مسجل بالفعل في هذه الدورة";
                return RedirectToAction("MyCourses", "Dashboard", new { area = "Student" });
            }

            var existingPayment = await _db.Payments
                .FirstOrDefaultAsync(p => p.EnrollmentId == enrollmentId && p.Status != PaymentStatus.Failed);

            if (existingPayment != null)
            {
                ViewBag.ExistingPayment = existingPayment;
            }

            ViewBag.Enrollment = enrollment;
            ViewBag.PageTitle = "رفع إثبات الدفع";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("payment")]
        public async Task<IActionResult> UploadPaymentProof(int enrollmentId, int gateway, IFormFile receipt)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var enrollment = await _db.Enrollments
                .Include(e => e.Course)
                .FirstOrDefaultAsync(e => e.Id == enrollmentId && e.StudentId == userId);

            if (enrollment == null)
            {
                TempData["Error"] = "التسجيل غير موجود";
                return RedirectToAction("Index", "Dashboard", new { area = "Student" });
            }

            if (receipt == null || receipt.Length == 0)
            {
                TempData["Error"] = "يرجى رفع صورة إيصال الدفع";
                return RedirectToAction(nameof(UploadPaymentProof), new { enrollmentId });
            }

            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".pdf" };
            var ext = Path.GetExtension(receipt.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(ext))
            {
                TempData["Error"] = "صيغة الملف غير مدعومة. يرجى رفع صورة (JPG, PNG) أو PDF";
                return RedirectToAction(nameof(UploadPaymentProof), new { enrollmentId });
            }

            if (receipt.Length > 10 * 1024 * 1024)
            {
                TempData["Error"] = "حجم الملف يتجاوز 10 ميجابايت";
                return RedirectToAction(nameof(UploadPaymentProof), new { enrollmentId });
            }

            var paymentGateway = (PaymentGateway)gateway;
            if (paymentGateway != PaymentGateway.Instapay &&
                paymentGateway != PaymentGateway.VodafoneCash &&
                paymentGateway != PaymentGateway.Fawry &&
                paymentGateway != PaymentGateway.Paymob &&
                paymentGateway != PaymentGateway.Stripe &&
                paymentGateway != PaymentGateway.PayPal &&
                paymentGateway != PaymentGateway.Other &&
                paymentGateway != PaymentGateway.Manual)
            {
                TempData["Error"] = "بوابة الدفع غير مدعومة";
                return RedirectToAction(nameof(UploadPaymentProof), new { enrollmentId });
            }

            var receiptUrl = await SaveFileAsync(receipt, "payment_proofs");

            var payment = new Payment
            {
                UserId = userId,
                EnrollmentId = enrollmentId,
                Amount = enrollment.TotalAmount,
                NetAmount = enrollment.TotalAmount,
                Method = PaymentMethod.Wallet,
                Gateway = paymentGateway,
                Status = PaymentStatus.Pending,
                PaymentNumber = $"PY-{DateTime.UtcNow:yyyyMMddHHmmss}-{RandomNumberGenerator.GetInt32(1000, 10000)}",
                Currency = "EGP",
                ReceiptUrl = receiptUrl,
                ExpiresAt = DateTime.UtcNow.AddDays(3)
            };

                _db.Payments.Add(payment);
                enrollment.PaymentId = payment.Id;
                enrollment.Status = EnrollmentStatus.Pending;
                await _db.SaveChangesAsync();

                _logger.LogInformation("Payment proof uploaded by user {UserId} for enrollment {EnrollmentId}, payment {PaymentId}", userId, enrollmentId, payment.Id);
                TempData["Success"] = "تم رفع إثبات الدفع بنجاح. سيتم مراجعته من قبل الإدارة وتفعيل الدورة خلال 24 ساعة.";
            return RedirectToAction("MyCourses", "Dashboard", new { area = "Student" });
        }

        public async Task<IActionResult> Pay(int enrollmentId)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var enrollment = await _db.Enrollments
                .Include(e => e.Course)
                .FirstOrDefaultAsync(e => e.Id == enrollmentId && e.StudentId == userId);

            if (enrollment == null)
            {
                TempData["Error"] = "التسجيل غير موجود";
                return RedirectToAction("Index", "Dashboard", new { area = "Student" });
            }

            if (enrollment.Status == EnrollmentStatus.Active)
            {
                TempData["Error"] = "أنت مسجل بالفعل في هذه الدورة";
                return RedirectToAction("MyCourses", "Dashboard", new { area = "Student" });
            }

            if (enrollment.PaymentId != null)
            {
                var existingPayment = await _db.Payments.FindAsync(enrollment.PaymentId);
                if (existingPayment != null && existingPayment.Status == PaymentStatus.Completed)
                {
                    TempData["Error"] = "تم دفع هذه الدورة بالفعل";
                    return RedirectToAction("MyCourses", "Dashboard", new { area = "Student" });
                }
            }

            var model = new PaymentViewModel
            {
                EnrollmentId = enrollment.Id,
                CourseTitle = enrollment.Course?.Title ?? "",
                Amount = enrollment.TotalAmount,
                SelectedMethod = "2",
                InstapayAccount = "01001234567",
                VodafonePhone = "01012345678"
            };

            ViewBag.PageTitle = "اختيار طريقة الدفع";
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("payment")]
        public async Task<IActionResult> InitiatePayment(int enrollmentId, int gateway)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            try
            {
                var enrollment = await _db.Enrollments
                    .Include(e => e.Course)
                    .FirstOrDefaultAsync(e => e.Id == enrollmentId && e.StudentId == userId);

                if (enrollment == null)
                {
                    TempData["Error"] = "التسجيل غير موجود";
                    return RedirectToAction("Index", "Dashboard", new { area = "Student" });
                }

                var paymentGateway = (PaymentGateway)gateway;
                if (paymentGateway != PaymentGateway.Instapay &&
                    paymentGateway != PaymentGateway.VodafoneCash &&
                    paymentGateway != PaymentGateway.Fawry &&
                    paymentGateway != PaymentGateway.Paymob &&
                    paymentGateway != PaymentGateway.Stripe)
                {
                    TempData["Error"] = "بوابة الدفع غير مدعومة";
                    return RedirectToAction(nameof(Pay), new { enrollmentId });
                }

                var payment = new Payment
                {
                    UserId = userId,
                    EnrollmentId = enrollmentId,
                    Amount = enrollment.TotalAmount,
                    NetAmount = enrollment.TotalAmount,
                    Method = PaymentMethod.Wallet,
                    Gateway = paymentGateway,
                    Status = PaymentStatus.Pending,
                    PaymentNumber = $"PY-{DateTime.UtcNow:yyyyMMddHHmmss}-{RandomNumberGenerator.GetInt32(1000, 10000)}",
                    Currency = "EGP",
                    ExpiresAt = DateTime.UtcNow.AddHours(2)
                };

                _db.Payments.Add(payment);
                enrollment.PaymentId = payment.Id;
                await _db.SaveChangesAsync();

                TempData["Success"] = "تم إنشاء الدفعة بنجاح. يرجى إتمام عملية الدفع";
                return RedirectToAction(nameof(PaymentCallback), new { id = payment.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initiate payment for user {UserId}, enrollment {EnrollmentId}", userId, enrollmentId);
                TempData["Error"] = $"حدث خطأ أثناء إنشاء الدفعة: {ex.Message}";
                return RedirectToAction(nameof(Pay), new { enrollmentId });
            }
        }

        // This page only displays the persisted state. Payment completion is never
        // decided by a client-supplied query parameter: it is set by a verified
        // gateway webhook or by an administrator approving the payment.
        [HttpGet]
        public async Task<IActionResult> PaymentCallback(int id)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);

            var payment = await _db.Payments
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId);

            if (payment == null)
            {
                TempData["Error"] = "الدفعة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Payment = payment;
            ViewBag.IsSuccess = payment.Status == PaymentStatus.Completed;
            ViewBag.TransactionRef = payment.GatewayTransactionId ?? payment.TransactionId ?? payment.PaymentNumber;
            ViewBag.Message = payment.Status == PaymentStatus.Completed
                ? "تم تأكيد الدفع."
                : payment.Status == PaymentStatus.Failed
                    ? "فشلت عملية الدفع. يرجى المحاولة مرة أخرى"
                    : "الدفعة قيد المراجعة. سيتم تفعيل الدورة بعد تأكيد الدفع.";
            ViewBag.PageTitle = "نتيجة الدفع";
            return View();
        }
    }
}
