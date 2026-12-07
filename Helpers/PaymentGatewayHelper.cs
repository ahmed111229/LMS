using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using LMS.Models.Entities;

namespace LMS.Helpers
{
    /// <summary>
    /// Simulated payment gateway helper - for development/demo purposes only.
    /// Real gateway integration required for production: Stripe, PayPal, Fawry, VodafoneCash, Instapay, Paymob.
    /// </summary>
    public static class PaymentGatewayHelper
    {
        public static string GeneratePaymentNumber()
        {
            return $"PAY-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper()}";
        }

        public static string GenerateTransactionId()
        {
            return $"TXN-{DateTime.UtcNow:yyyyMMddHHmmss}-{RandomNumberGenerator.GetInt32(1000, 9999)}";
        }

        public static InstapayPaymentResponse GenerateInstapayPayment(decimal amount, string reference)
        {
            return new InstapayPaymentResponse
            {
                Success = true,
                Reference = reference,
                // Simulated account data -replace with real API integration
                AccountNumber = "0123456789", // SIMULATED: actual Instapay account number
                AccountName = "LMS Academy", // SIMULATED: actual receiver name
                Amount = amount,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                QrCodeData = $"instapay://payment?ref={Uri.EscapeDataString(reference)}&amount={amount.ToString(CultureInfo.InvariantCulture)}"
            };
        }

        public static VodafoneCashResponse GenerateVodafoneCashPayment(decimal amount, string reference)
        {
            return new VodafoneCashResponse
            {
                Success = true,
                Reference = reference,
                // Simulated phone number - replace with real API integration
                PhoneNumber = "01012345678", // SIMULATED: actual Vodafone Cash number
                Amount = amount,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            };
        }

        public static FawryPaymentResponse GenerateFawryPayment(decimal amount, string reference, string customerName, string customerEmail)
        {
            // SIMULATED: real credentials must come from configuration, never source.
            var merchantCode = Environment.GetEnvironmentVariable("FAWRY_MERCHANT_CODE") ?? "SIMULATED_MERCHANT";
            var securityKey = Environment.GetEnvironmentVariable("FAWRY_SECURITY_KEY") ?? "NOT_A_REAL_KEY";
            var signData = $"{merchantCode}{reference}{amount}{securityKey}";
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(signData));
            var signature = BitConverter.ToString(hash).Replace("-", "").ToLower();

            return new FawryPaymentResponse
            {
                Success = true,
                MerchantCode = merchantCode,
                Reference = reference,
                CustomerName = customerName,
                CustomerEmail = customerEmail,
                Amount = amount,
                // Simulated signature - replace with real Fawry API signature generation
                Signature = signature,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            };
        }

        public static PaymobPaymentResponse GeneratePaymobPayment(decimal amount, string reference, string customerEmail)
        {
            return new PaymobPaymentResponse
            {
                Success = true,
                Reference = reference,
                Amount = amount,
                // SIMULATED: real Paymob iframe/token must come from configuration.
                PaymentUrl = "https://accept.paymob.com/api/acceptance/iframes/000000?payment_token=NOT_A_REAL_TOKEN",
                IframeId = "000000"
            };
        }

        /// <summary>
        /// Verification entry point. This implementation is a simulator and is disabled
        /// by default: a client-supplied response must never activate a payment in production.
        /// Set LMS_ALLOW_SIMULATED_PAYMENTS=true only in non-production demo environments.
        /// A real gateway integration should replace this method and validate the response
        /// against the gateway API before returning IsValid = true.
        /// </summary>
        public static PaymentVerificationResult VerifyPayment(string gateway, string transactionId, string gatewayResponse)
        {
            if (!string.Equals(
                    Environment.GetEnvironmentVariable("LMS_ALLOW_SIMULATED_PAYMENTS"),
                    "true",
                    StringComparison.OrdinalIgnoreCase))
            {
                return new PaymentVerificationResult
                {
                    IsValid = false,
                    GatewayTransactionId = transactionId,
                    Amount = 0,
                    Status = PaymentStatus.Failed,
                    Message = "تحقق الدفع من بوابة حقيقية غير متاح في هذه البيئة",
                    Simulated = false
                };
            }

            // SIMULATED ONLY: no gateway API call is made here.
            var lowerGateway = gateway?.ToLowerInvariant() ?? string.Empty;
            bool isValid = lowerGateway switch
            {
                "stripe" or "paypal" or "fawry" or "vodafonecash" or "instapay" or "paymob" => true,
                _ => false
            };

            return new PaymentVerificationResult
            {
                IsValid = isValid,
                GatewayTransactionId = transactionId,
                Amount = 0, // SIMULATED: actual amount from gateway response
                Status = isValid ? PaymentStatus.Completed : PaymentStatus.Failed,
                Message = isValid ? "تم تأكيد الدفع بنجاح (محاكاة)" : "فشل تحقق الدفع من البوابة",
                Simulated = true
            };
        }

        public static string GeneratePaymentQrData(string gateway, string reference, decimal amount)
        {
            var safeReference = Uri.EscapeDataString(reference ?? string.Empty);
            var safeAmount = amount.ToString(CultureInfo.InvariantCulture);

            return gateway switch
            {
                "Instapay" => $"instapay://payment?ref={safeReference}&amount={safeAmount}",
                "VodafoneCash" => $"vodafonecash://pay?ref={safeReference}&amount={safeAmount}",
                "Fawry" => $"fawry://pay?ref={safeReference}&amount={safeAmount}",
                _ => $"payment://{safeReference}"
            };
        }
    }

    public class InstapayPaymentResponse
    {
        public bool Success { get; set; }
        public string Reference { get; set; } = "";
        public string AccountNumber { get; set; } = "";
        public string AccountName { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime ExpiresAt { get; set; }
        public string? QrCodeData { get; set; }
    }

    public class VodafoneCashResponse
    {
        public bool Success { get; set; }
        public string Reference { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime ExpiresAt { get; set; }
    }

    public class FawryPaymentResponse
    {
        public bool Success { get; set; }
        public string MerchantCode { get; set; } = "";
        public string Reference { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public string CustomerEmail { get; set; } = "";
        public decimal Amount { get; set; }
        public string Signature { get; set; } = "";
        public DateTime ExpiresAt { get; set; }
    }

    public class PaymobPaymentResponse
    {
        public bool Success { get; set; }
        public string Reference { get; set; } = "";
        public decimal Amount { get; set; }
        public string PaymentUrl { get; set; } = "";
        public string IframeId { get; set; } = "";
    }

    public class PaymentVerificationResult
    {
        public bool IsValid { get; set; }
        public string GatewayTransactionId { get; set; } = "";
        public decimal Amount { get; set; }
        public PaymentStatus Status { get; set; }
        public string Message { get; set; } = "";
        // True when the result came from the demo simulator, never from a real gateway.
        // Callers must reject simulated results outside explicitly configured demo environments.
        public bool Simulated { get; set; }
    }
}
