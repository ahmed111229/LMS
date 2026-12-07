using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using LMS.Services;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class PaymentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<PaymentsController> _logger;
        private readonly IAuditLogger _audit;
        private readonly IPaymentActivationService _activation;

        public PaymentsController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            ILogger<PaymentsController> logger,
            IAuditLogger audit,
            IPaymentActivationService activation)
        {
            _db = db;
            _userManager = userManager;
            _logger = logger;
            _audit = audit;
            _activation = activation;
        }

        public async Task<IActionResult> Index(string? status, string? gateway, string? search, DateTime? from, DateTime? to, int page = 1)
        {
            const int pageSize = 20;

            var query = _db.Payments
                .Include(p => p.User)
                .Include(p => p.Enrollment).ThenInclude(e => e!.Course)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PaymentStatus>(status, out var paymentStatus))
                query = query.Where(p => p.Status == paymentStatus);

            if (!string.IsNullOrWhiteSpace(gateway) && Enum.TryParse<PaymentGateway>(gateway, out var paymentGateway))
                query = query.Where(p => p.Gateway == paymentGateway);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p =>
                    p.PaymentNumber.Contains(search) ||
                    p.User.FirstName.Contains(search) ||
                    p.User.LastName.Contains(search) ||
                    p.User.Email!.Contains(search) ||
                    p.TransactionId!.Contains(search));

            if (from.HasValue)
                query = query.Where(p => p.CreatedAt >= from.Value);

            if (to.HasValue)
                query = query.Where(p => p.CreatedAt <= to.Value.AddDays(1));

            var total = await query.CountAsync();
            var payments = await query
                .OrderByDescending(p => p.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Payments = payments;
            ViewBag.StatusFilter = status;
            ViewBag.GatewayFilter = gateway;
            ViewBag.Search = search;
            ViewBag.From = from;
            ViewBag.To = to;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
            ViewBag.TotalAmount = await query.SumAsync(p => (decimal?)p.NetAmount) ?? 0;
            ViewBag.PendingCount = await query.CountAsync(p => p.Status == PaymentStatus.Pending);
            ViewBag.CompletedCount = await query.CountAsync(p => p.Status == PaymentStatus.Completed);
            ViewBag.PageTitle = "إدارة المدفوعات";
            return View();
        }

        public async Task<IActionResult> Details(int id)
        {
            var payment = await _db.Payments
                .Include(p => p.User)
                .Include(p => p.Enrollment).ThenInclude(e => e!.Course)
                .Include(p => p.Subscription)
                .Include(p => p.Installment)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (payment == null)
            {
                TempData["Error"] = "الدفعة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            var installments = await _db.Installments
                .Where(i => i.PaymentId == id)
                .OrderBy(i => i.InstallmentNumber)
                .ToListAsync();

            ViewBag.Payment = payment;
            ViewBag.Installments = installments;
            ViewBag.PageTitle = $"تفاصيل الدفعة: {payment.PaymentNumber}";
            return View(payment);
        }

        public IActionResult CreateManual()
        {
            ViewBag.PaymentMethods = new List<SelectListItem>
            {
                new SelectListItem { Value = "1", Text = "نقدي" },
                new SelectListItem { Value = "3", Text = "تحويل بنكي" }
            };
            ViewBag.PageTitle = "إنشاء دفعة يدوية";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateManual(int userId, decimal amount, int method, string? notes, int? enrollmentId)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(userId.ToString());
                if (user == null)
                {
                    TempData["Error"] = "المستخدم غير موجود";
                    return RedirectToAction(nameof(Index));
                }

                var payment = new Payment
                {
                    UserId = userId,
                    Amount = amount,
                    NetAmount = amount,
                    Method = (PaymentMethod)method,
                    Gateway = PaymentGateway.Manual,
                    Status = PaymentStatus.Completed,
                    PaymentNumber = $"MAN-{DateTime.UtcNow:yyyyMMddHHmmss}-{RandomNumberGenerator.GetInt32(100, 1000)}",
                    Notes = notes,
                    EnrollmentId = enrollmentId,
                    PaidAt = DateTime.UtcNow
                };

                _db.Payments.Add(payment);
                await _db.SaveChangesAsync();

                if (enrollmentId.HasValue)
                {
                    var enrollment = await _db.Enrollments.FindAsync(enrollmentId.Value);
                    if (enrollment != null)
                    {
                        enrollment.PaidAmount = amount;
                        enrollment.PaymentId = payment.Id;
                        enrollment.Status = EnrollmentStatus.Active;
                        enrollment.EnrolledAt = DateTime.UtcNow;
                    }
                }

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إنشاء الدفعة اليدوية بنجاح";
                return RedirectToAction(nameof(Details), new { id = payment.Id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء إنشاء الدفعة: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            try
            {
                var result = await _activation.ActivateAsync(id);
                if (!result.Success)
                {
                    TempData["Error"] = result.Message;
                    return RedirectToAction(nameof(Index));
                }

                _audit.Log("Payment.ApprovedByAdmin", $"Payment:{id}");
                TempData["Success"] = "تم تأكيد الدفع بنجاح";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to approve payment {PaymentId}", id);
                TempData["Error"] = $"حدث خطأ أثناء تأكيد الدفعة: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? reason)
        {
            try
            {
                var payment = await _db.Payments
                    .Include(p => p.Enrollment)
                    .FirstOrDefaultAsync(p => p.Id == id && p.Status == PaymentStatus.Pending);

                if (payment == null)
                {
                    TempData["Error"] = "الدفعة غير موجودة أو تمت معالجتها بالفعل";
                    return RedirectToAction(nameof(Index));
                }

                payment.Status = PaymentStatus.Failed;
                payment.Notes = (payment.Notes + " | رفض: " + reason).Trim(' ', '|');
                await _db.SaveChangesAsync();

                if (payment.Enrollment != null)
                {
                    payment.Enrollment.Status = EnrollmentStatus.Cancelled;
                    await _db.SaveChangesAsync();
                }

                TempData["Success"] = "تم رفض الدفعة";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to reject payment {PaymentId}", id);
                TempData["Error"] = $"حدث خطأ أثناء رفض الدفعة: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Refund(int id, decimal? amount, string? reason)
        {
            try
            {
                var payment = await _db.Payments
                    .Include(p => p.Enrollment)
                    .FirstOrDefaultAsync(p => p.Id == id && p.Status == PaymentStatus.Completed);

                if (payment == null)
                {
                    TempData["Error"] = "الدفعة غير موجودة أو غير قابلة للاسترداد";
                    return RedirectToAction(nameof(Index));
                }

                var refundAmount = amount ?? payment.NetAmount;

                if (refundAmount >= payment.NetAmount)
                {
                    payment.Status = PaymentStatus.Refunded;
                    payment.RefundAmount = refundAmount;
                    payment.RefundedAt = DateTime.UtcNow;
                    payment.RefundReason = reason;

                    if (payment.Enrollment != null)
                    {
                        payment.Enrollment.Status = EnrollmentStatus.Refunded;
                    }
                }
                else
                {
                    payment.Status = PaymentStatus.PartiallyRefunded;
                    payment.RefundAmount = refundAmount;
                    payment.RefundedAt = DateTime.UtcNow;
                    payment.RefundReason = reason;
                }

                await _db.SaveChangesAsync();
                _logger.LogInformation("Payment {PaymentId} refunded ({Amount}) by admin, reason: {Reason}", id, refundAmount, reason);
                _audit.Log("Payment.Refunded", $"Payment:{id}", $"Amount:{refundAmount}");
                TempData["Success"] = "تم استرداد الدفعة بنجاح";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to refund payment {PaymentId}", id);
                TempData["Error"] = $"حدث خطأ أثناء استرداد الدفعة: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> ExportExcel(string? status, string? gateway, string? search, DateTime? from, DateTime? to)
        {
            var query = _db.Payments
                .Include(p => p.User)
                .Include(p => p.Enrollment).ThenInclude(e => e!.Course)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PaymentStatus>(status, out var paymentStatus))
                query = query.Where(p => p.Status == paymentStatus);

            if (!string.IsNullOrWhiteSpace(gateway) && Enum.TryParse<PaymentGateway>(gateway, out var paymentGateway))
                query = query.Where(p => p.Gateway == paymentGateway);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p =>
                    p.PaymentNumber.Contains(search) ||
                    p.User.FirstName.Contains(search) ||
                    p.User.LastName.Contains(search));

            if (from.HasValue) query = query.Where(p => p.CreatedAt >= from.Value);
            if (to.HasValue) query = query.Where(p => p.CreatedAt <= to.Value.AddDays(1));

            var payments = await query.OrderByDescending(p => p.CreatedAt).ToListAsync();

            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("المدفوعات");

            sheet.Cells[1, 1].Value = "رقم الدفعة";
            sheet.Cells[1, 2].Value = "الطالب";
            sheet.Cells[1, 3].Value = "البريد الإلكتروني";
            sheet.Cells[1, 4].Value = "المبلغ";
            sheet.Cells[1, 5].Value = "صافي المبلغ";
            sheet.Cells[1, 6].Value = "طريقة الدفع";
            sheet.Cells[1, 7].Value = "الحالة";
            sheet.Cells[1, 8].Value = "تاريخ الإنشاء";
            sheet.Cells[1, 9].Value = "تاريخ الدفع";
            sheet.Cells[1, 10].Value = "ملاحظات";

            using var headerRange = sheet.Cells[1, 1, 1, 10];
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
            headerRange.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);

            int row = 2;
            foreach (var p in payments)
            {
                sheet.Cells[row, 1].Value = ExcelSanitizer.Safe(p.PaymentNumber);
                sheet.Cells[row, 2].Value = ExcelSanitizer.Safe(p.User.FullName);
                sheet.Cells[row, 3].Value = ExcelSanitizer.Safe(p.User.Email);
                sheet.Cells[row, 4].Value = p.Amount;
                sheet.Cells[row, 5].Value = p.NetAmount;
                sheet.Cells[row, 6].Value = ExcelSanitizer.Safe(p.Method.ToString());
                sheet.Cells[row, 7].Value = ExcelSanitizer.Safe(p.Status.ToString());
                sheet.Cells[row, 8].Value = ExcelSanitizer.Safe(p.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
                sheet.Cells[row, 9].Value = ExcelSanitizer.Safe(p.PaidAt?.ToString("yyyy-MM-dd HH:mm"));
                sheet.Cells[row, 10].Value = ExcelSanitizer.Safe(p.Notes);
                row++;
            }

            sheet.Cells[sheet.Dimension.Address].AutoFitColumns();

            var stream = new MemoryStream();
            package.SaveAs(stream);
            stream.Position = 0;

            return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Payments_{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }

        public async Task<IActionResult> Installments(int paymentId)
        {
            var payment = await _db.Payments
                .Include(p => p.User)
                .FirstOrDefaultAsync(p => p.Id == paymentId);

            if (payment == null)
            {
                TempData["Error"] = "الدفعة غير موجودة";
                return RedirectToAction(nameof(Index));
            }

            var installments = await _db.Installments
                .Where(i => i.PaymentId == paymentId)
                .OrderBy(i => i.InstallmentNumber)
                .ToListAsync();

            ViewBag.Payment = payment;
            ViewBag.Installments = installments;
            ViewBag.PageTitle = $"الأقساط: {payment.PaymentNumber}";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddInstallment(int paymentId, decimal amount, DateTime dueDate)
        {
            try
            {
                var payment = await _db.Payments.FindAsync(paymentId);
                if (payment == null)
                {
                    TempData["Error"] = "الدفعة غير موجودة";
                    return RedirectToAction(nameof(Index));
                }

                var installmentCount = await _db.Installments.CountAsync(i => i.PaymentId == paymentId);

                _db.Installments.Add(new Installment
                {
                    PaymentId = paymentId,
                    InstallmentNumber = installmentCount + 1,
                    Amount = amount,
                    DueDate = dueDate,
                    Status = InstallmentStatus.Pending
                });

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم إضافة القسط بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ أثناء إضافة القسط: {ex.Message}";
            }

            return RedirectToAction(nameof(Installments), new { paymentId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkInstallmentPaid(int id, int paymentId)
        {
            try
            {
                var installment = await _db.Installments
                    .FirstOrDefaultAsync(i => i.Id == id && i.PaymentId == paymentId);

                if (installment == null)
                {
                    TempData["Error"] = "القسط غير موجود";
                    return RedirectToAction(nameof(Installments), new { paymentId });
                }

                installment.Status = InstallmentStatus.Paid;
                installment.PaidAt = DateTime.UtcNow;
                installment.PaidAmount = installment.Amount;
                installment.Notes = "تم السداد";

                await _db.SaveChangesAsync();
                TempData["Success"] = "تم تأكيد سداد القسط بنجاح";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"حدث خطأ: {ex.Message}";
            }

            return RedirectToAction(nameof(Installments), new { paymentId });
        }
    }
}
