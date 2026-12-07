using System.Text;
using System.Text.Json;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using LMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace LMS.Controllers
{
    /// <summary>
    /// Signed payment webhook. This is the only anonymous endpoint allowed to
    /// activate a payment. A shared HMAC secret must be configured via
    /// Payments:WebhookSecret (or Payments:Webhooks:{gateway}:Secret).
    ///
    /// Expected JSON body (normalized across gateways):
    /// { "paymentId": 12, "transactionId": "TXN-...", "status": "paid",
    ///   "amount": 100.00, "currency": "EGP" }
    /// Headers: X-LMS-Timestamp (unix seconds), X-LMS-Signature (sha256=&lt;hex&gt;).
    /// Signature = HMAC-SHA256(secret, timestamp + "." + rawBody).
    /// </summary>
    [ApiController]
    [Route("api/payments/webhook/{gateway}")]
    public sealed class PaymentWebhookController : ControllerBase
    {
        private const int MaxBodyBytes = 64 * 1024;
        private const int MaxCurrencyLength = 10;

        private readonly ApplicationDbContext _db;
        private readonly IConfiguration _configuration;
        private readonly IPaymentActivationService _activation;
        private readonly IAuditLogger _audit;
        private readonly IMemoryCache _cache;
        private readonly ILogger<PaymentWebhookController> _logger;

        public PaymentWebhookController(
            ApplicationDbContext db,
            IConfiguration configuration,
            IPaymentActivationService activation,
            IAuditLogger audit,
            IMemoryCache cache,
            ILogger<PaymentWebhookController> logger)
        {
            _db = db;
            _configuration = configuration;
            _activation = activation;
            _audit = audit;
            _cache = cache;
            _logger = logger;
        }

        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting("webhook")]
        public async Task<IActionResult> Handle(string gateway, CancellationToken cancellationToken)
        {
            if (!Enum.TryParse<PaymentGateway>(gateway, true, out var gatewayEnum) ||
                !IsSupportedGateway(gatewayEnum))
                return BadRequest(new { received = false, error = "unsupported_gateway" });

            var secret = _configuration[$"Payments:Webhooks:{gatewayEnum}:Secret"];
            if (string.IsNullOrWhiteSpace(secret))
                secret = _configuration["Payments:WebhookSecret"];

            if (string.IsNullOrWhiteSpace(secret) || secret.Length < 16)
            {
                _logger.LogError("Payment webhook rejected: no valid HMAC secret configured for {Gateway}", gatewayEnum);
                return StatusCode(503, new { received = false, error = "webhook_not_configured" });
            }

            using var buffer = new MemoryStream();
            await Request.Body.CopyToAsync(buffer, cancellationToken);
            if (buffer.Length == 0 || buffer.Length > MaxBodyBytes)
                return BadRequest(new { received = false, error = "invalid_body" });

            var rawBody = Encoding.UTF8.GetString(buffer.ToArray());

            if (!WebhookSignatureVerifier.TryVerify(
                    secret,
                    Request.Headers["X-LMS-Timestamp"],
                    Request.Headers["X-LMS-Signature"],
                    rawBody,
                    out var signature))
                return Unauthorized(new { received = false, error = "invalid_signature" });

            // Reject replayed deliveries for the duration of the allowed timestamp window.
            var replayKey = $"payment-webhook:{gatewayEnum}:{signature}";
            if (_cache.TryGetValue(replayKey, out _))
                return Unauthorized(new { received = false, error = "replayed_webhook" });
            _cache.Set(replayKey, true, TimeSpan.FromMinutes(10));

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(rawBody);
            }
            catch (JsonException)
            {
                return BadRequest(new { received = false, error = "invalid_json" });
            }

            using (document)
            {
                var root = document.RootElement;
                var paymentId = ReadInt(root, "paymentId");
                var transactionId = ReadString(root, "transactionId");
                var status = ReadString(root, "status");
                var amount = ReadDecimal(root, "amount");
                var currency = ReadString(root, "currency");

                if (paymentId == null || string.IsNullOrWhiteSpace(transactionId) ||
                    string.IsNullOrWhiteSpace(status) || amount == null)
                    return BadRequest(new { received = false, error = "missing_fields" });

                var payment = await _db.Payments
                    .FirstOrDefaultAsync(p => p.Id == paymentId.Value, cancellationToken);
                if (payment == null)
                    return NotFound(new { received = false, error = "payment_not_found" });

                if (payment.Gateway != gatewayEnum ||
                    (!string.IsNullOrEmpty(payment.GatewayTransactionId) &&
                     !string.Equals(payment.GatewayTransactionId, transactionId, StringComparison.Ordinal)))
                    return BadRequest(new { received = false, error = "gateway_mismatch" });

                var expectedCurrency = string.IsNullOrWhiteSpace(currency)
                    ? payment.Currency
                    : currency;
                if (expectedCurrency.Length > MaxCurrencyLength ||
                    !string.Equals(expectedCurrency, payment.Currency, StringComparison.OrdinalIgnoreCase))
                    return BadRequest(new { received = false, error = "currency_mismatch" });

                if (Math.Abs(payment.NetAmount - amount.Value) > 0.01m)
                    return BadRequest(new { received = false, error = "amount_mismatch" });

                var normalizedStatus = status.Trim().ToLowerInvariant();
                if (IsSuccessStatus(normalizedStatus))
                {
                    var result = await _activation.ActivateAsync(payment.Id, cancellationToken);
                    if (!result.Success && result.Status != PaymentStatus.Completed)
                        return Conflict(new { received = false, error = "activation_failed" });
                }
                else if (IsFailureStatus(normalizedStatus))
                {
                    if (payment.Status is PaymentStatus.Pending or PaymentStatus.Processing)
                    {
                        payment.Status = PaymentStatus.Failed;
                        _audit.Log("Payment.WebhookFailed", $"Payment:{payment.Id}", transactionId);
                    }
                }
                else
                {
                    return Ok(new { received = true, ignored = true, status = normalizedStatus });
                }

                if (string.IsNullOrEmpty(payment.GatewayTransactionId))
                    payment.GatewayTransactionId = transactionId.Length <= 100 ? transactionId : transactionId[..100];
                payment.GatewayResponse = rawBody.Length <= 500 ? rawBody : rawBody[..500];
                await _db.SaveChangesAsync(cancellationToken);

                _audit.Log("Payment.WebhookAccepted", $"Payment:{payment.Id}",
                    $"Gateway:{gatewayEnum} Status:{normalizedStatus} Transaction:{transactionId}");

                return Ok(new { received = true, paymentId = payment.Id, status = normalizedStatus });
            }
        }

        private static bool IsSupportedGateway(PaymentGateway gateway) => gateway is
            PaymentGateway.Instapay or PaymentGateway.VodafoneCash or PaymentGateway.Fawry or
            PaymentGateway.Paymob or PaymentGateway.Stripe or PaymentGateway.PayPal;

        private static bool IsSuccessStatus(string status) => status is
            "paid" or "success" or "succeeded" or "completed" or "captured" or "approved";

        private static bool IsFailureStatus(string status) => status is
            "failed" or "failure" or "canceled" or "cancelled" or "declined" or "rejected" or "expired";


        private static string? ReadString(JsonElement root, string name) =>
            root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        private static int? ReadInt(JsonElement root, string name) =>
            root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
            value.TryGetInt32(out var result)
                ? result
                : null;

        private static decimal? ReadDecimal(JsonElement root, string name) =>
            root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
            value.TryGetDecimal(out var result)
                ? result
                : null;
    }
}
