using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Payments;

public sealed record PayosLinkResult(long OrderCode, string CheckoutUrl, string QrCode, DateTime ExpiresAt);

public static class PayosHelper
{
    // Đã bỏ voucher/giảm giá. Cột Discount* trong DB giữ lại cho hóa đơn cũ.
    public static (decimal DiscountAmount, string? DiscountReason) RejectDiscount(decimal discountAmount) =>
        discountAmount == 0
            ? (0m, null)
            : throw new BusinessException("DISCOUNT_DISABLED", "Hệ thống không còn áp dụng voucher/giảm giá.");

    public static string ComputeDataSignature(JsonElement data, string checksumKey)
    {
        if (data.ValueKind != JsonValueKind.Object) return "";
        var pairs = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var prop in data.EnumerateObject())
        {
            var val = prop.Value.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => "",
                JsonValueKind.String => prop.Value.GetString() ?? "",
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => prop.Value.GetRawText()
            };
            pairs[prop.Name] = val;
        }
        var raw = string.Join("&", pairs.Select(kv => $"{kv.Key}={kv.Value}"));
        return ComputeHmacSha256(raw, checksumKey);
    }

    public static bool VerifyWebhookSignature(JsonElement data, string? signature, string checksumKey)
    {
        if (string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(checksumKey))
            return false;
        var expected = ComputeDataSignature(data, checksumKey);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected.ToLowerInvariant()),
            Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant()));
    }

    public static string ComputeHmacSha256(string payload, string key)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    public static long GenerateOrderCode()
    {
        var epochMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var rand = RandomNumberGenerator.GetInt32(10, 99);
        return long.Parse($"{epochMs % 10_000_000_000L}{rand}");
    }

    // Strictly called OUTSIDE any DB Transaction (HttpClient("PayOS") 15s hard timeout)
    public static async Task<PayosLinkResult> CreateLinkAsync(
        IHttpClientFactory httpClientFactory,
        IConfiguration config,
        IHostEnvironment env,
        long orderCode,
        decimal amount,
        string description,
        int ttlMinutes,
        CancellationToken ct)
    {
        var expiresAt = DateTime.Now.AddMinutes(ttlMinutes);
        var clientId = config["PayOS:ClientId"];
        var apiKey = config["PayOS:ApiKey"];
        var checksumKey = config["PayOS:ChecksumKey"];

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(checksumKey))
        {
            if (env.IsDevelopment())
            {
                return new PayosLinkResult(
                    orderCode,
                    $"https://pay.payos.vn/web/dev-{orderCode}",
                    $"00020101021238570010A000000727012700069704220113PHANTOM{orderCode}5303704540{(int)amount}5802VN6304DEV",
                    expiresAt);
            }
            throw new BusinessException("PAYOS_NOT_CONFIGURED", "Chưa cấu hình cổng thanh toán PayOS.", 500);
        }

        var returnUrl = config["PayOS:ReturnUrl"] ?? "http://localhost:5173/console/payments";
        var cancelUrl = config["PayOS:CancelUrl"] ?? returnUrl;
        var intAmt = (int)Math.Round(amount);
        var sigRaw = $"amount={intAmt}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}";
        var sig = ComputeHmacSha256(sigRaw, checksumKey);

        try
        {
            var client = httpClientFactory.CreateClient("PayOS");
            using var reqMsg = new HttpRequestMessage(HttpMethod.Post, "/v2/payment-requests");
            reqMsg.Headers.Add("x-client-id", clientId);
            reqMsg.Headers.Add("x-api-key", apiKey);
            reqMsg.Content = new StringContent(JsonSerializer.Serialize(new
            {
                orderCode,
                amount = intAmt,
                description,
                returnUrl,
                cancelUrl,
                signature = sig
            }), Encoding.UTF8, "application/json");

            using var resp = await client.SendAsync(reqMsg, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            if (!resp.IsSuccessStatusCode || !doc.RootElement.TryGetProperty("data", out var dataEl) || dataEl.ValueKind != JsonValueKind.Object)
                throw new BusinessException("PAYOS_ERROR", "Không thể tạo liên kết thanh toán PayOS.", 502);

            var checkoutUrl = dataEl.TryGetProperty("checkoutUrl", out var u) ? u.GetString() ?? "" : "";
            var qrCode = dataEl.TryGetProperty("qrCode", out var q) ? q.GetString() ?? "" : "";
            return new PayosLinkResult(orderCode, checkoutUrl, qrCode, expiresAt);
        }
        catch (TaskCanceledException)
        {
            throw new BusinessException("EXTERNAL_SERVICE_TIMEOUT", "Cổng thanh toán PayOS phản hồi quá 15 giây, vui lòng thử lại.", 504);
        }
    }
}
