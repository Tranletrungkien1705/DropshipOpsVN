using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;

namespace DropshipOpsVN.Models;

/// <summary>Cấu hình lịch gửi báo cáo định kỳ (PulseSchedule).</summary>
public sealed record PulseSchedule(
    string Cadence,
    string ScheduleTimeUtc,
    string DayOfWeek,
    DateTime? NextRunAtUtc);

/// <summary>Đăng ký nhận báo cáo định kỳ BI (Scheduled Pulse Digest).</summary>
public class ReportPulseSubscription
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string ReportKey { get; set; } = "revenue-pnl";

    [MaxLength(80)]
    public string ChannelFilter { get; set; } = "Tất cả";

    [MaxLength(100)]
    public string CategoryFilter { get; set; } = "Tất cả";

    [Required, MaxLength(24)]
    public string Cadence { get; set; } = "DAILY"; // HOURLY | DAILY | WEEKLY

    [MaxLength(16)]
    public string ScheduleTimeUtc { get; set; } = "01:00"; // 08:00 GMT+7

    [MaxLength(16)]
    public string DayOfWeek { get; set; } = "MON";

    [Required, MaxLength(24)]
    public string DeliveryChannel { get; set; } = "ZALO_ZNS"; // EMAIL | ZALO_ZNS | WEBHOOK | IN_APP

    [Required, MaxLength(200)]
    public string RecipientTarget { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;
    public int SendCount { get; set; }

    [MaxLength(600)]
    public string LastDigestSummary { get; set; } = string.Empty;

    public DateTime? LastSentAtUtc { get; set; }
    public DateTime NextRunAtUtc { get; set; } = DateTime.UtcNow.AddHours(1);
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public PulseSchedule ToSchedule() => new(Cadence, ScheduleTimeUtc, DayOfWeek, NextRunAtUtc);
}

/// <summary>Quy tắc cảnh báo ngưỡng BI (tỷ lệ hoàn COD, tụt biên lãi, tồn kho cạn SKU).</summary>
public class ThresholdAlertRule
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string RuleName { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string MetricType { get; set; } = "COD_RETURN_RATE"; // COD_RETURN_RATE | MARGIN_DROP | SKU_STOCKOUT

    [Required, MaxLength(12)]
    public string ComparisonOp { get; set; } = "GT"; // GT | GTE | LT | LTE

    public decimal ThresholdValue { get; set; }

    [MaxLength(80)]
    public string ChannelFilter { get; set; } = "Tất cả";

    [Required, MaxLength(20)]
    public string Severity { get; set; } = "HIGH"; // CRITICAL | HIGH | MEDIUM

    public int CooldownMinutes { get; set; } = 60;
    public bool IsEnabled { get; set; } = true;
    public int TriggerCount { get; set; }

    public DateTime? LastEvaluatedAtUtc { get; set; }
    public DateTime? LastTriggeredAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Lịch sử sự kiện cảnh báo ngưỡng BI được kích hoạt.</summary>
public class ThresholdAlertEvent
{
    public int Id { get; set; }

    [Required, MaxLength(48)]
    public string EventCode { get; set; } = string.Empty;

    public int RuleId { get; set; }

    [Required, MaxLength(40)]
    public string RuleCode { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string RuleName { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string MetricType { get; set; } = string.Empty;

    public decimal ActualValue { get; set; }
    public decimal ThresholdValue { get; set; }

    [Required, MaxLength(20)]
    public string Severity { get; set; } = "HIGH";

    [MaxLength(80)]
    public string EntityRef { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Summary { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Recommendation { get; set; } = string.Empty;

    [Required, MaxLength(24)]
    public string Status { get; set; } = "OPEN"; // OPEN | ACKNOWLEDGED | RESOLVED

    public DateTime TriggeredAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAtUtc { get; set; }
}

/// <summary>Chế độ xem BI đã lưu kèm bộ lọc chéo (Cross-Filter + Saved View).</summary>
public class SavedBiView
{
    public int Id { get; set; }

    [Required, MaxLength(48)]
    public string ViewCode { get; set; } = string.Empty;

    [Required, MaxLength(140)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string ScreenKey { get; set; } = "reports"; // reports | overview | orders

    [MaxLength(60)]
    public string ReportKey { get; set; } = "revenue-pnl";

    public string FiltersJson { get; set; } = "{}";
    public string CrossFiltersJson { get; set; } = "[]";
    public bool IsPinned { get; set; }

    [MaxLength(120)]
    public string OwnerKey { get; set; } = "public-workspace";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Truy vấn Drill-down đa chiều từ biểu đồ BI / Dashboard xuống dữ liệu gốc.</summary>
public sealed record DrilldownQuery(
    string Metric,
    string Dimension,
    string Value,
    string? Channel = null,
    string? Category = null,
    string? SearchQuery = null,
    int Page = 1,
    int PageSize = 15);

/// <summary>Ảnh chụp nhanh báo cáo BI chia sẻ chỉ đọc (Shared Snapshot) có thời hạn.</summary>
public class SharedSnapshot
{
    public int Id { get; set; }

    [Required, MaxLength(48)]
    public string SnapshotCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(60)]
    public string ReportKey { get; set; } = "revenue-pnl";

    public string FiltersJson { get; set; } = "{}";
    public string SummaryJson { get; set; } = "{}";
    public string PayloadJson { get; set; } = "{}";

    [MaxLength(120)]
    public string CreatedBy { get; set; } = "Chủ Shop Public";

    public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddHours(72);
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int ViewCount { get; set; }
    public bool IsRevoked { get; set; }
}

/// <summary>Token snapshot ký HMAC-SHA256 kèm hạn dùng (UTC Unix Seconds) cho liên kết chỉ đọc.</summary>
public sealed record PublicSnapshotToken(
    string SnapshotCode,
    long ExpiresUnixSeconds,
    string Signature)
{
    public string Encode() => $"{SnapshotCode}.{ExpiresUnixSeconds}.{Signature}";

    public static PublicSnapshotToken Create(string snapshotCode, DateTime expiresAtUtc, string secret)
    {
        var expUnix = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var sig = ComputeSignature(snapshotCode, expUnix, secret);
        return new PublicSnapshotToken(snapshotCode, expUnix, sig);
    }

    public static bool TryParseAndVerify(
        string? rawToken,
        string secret,
        DateTime utcNow,
        out PublicSnapshotToken? parsed,
        out string failureReason)
    {
        parsed = null;
        failureReason = "INVALID";

        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return false;
        }

        var parts = rawToken.Trim().Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        var code = parts[0].Trim();
        if (string.IsNullOrWhiteSpace(code) || !long.TryParse(parts[1], out var expUnix))
        {
            return false;
        }

        var providedSig = parts[2].Trim();
        if (string.IsNullOrWhiteSpace(providedSig))
        {
            return false;
        }

        var expectedSig = ComputeSignature(code, expUnix, secret);
        var providedBytes = Encoding.UTF8.GetBytes(providedSig);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedSig);

        if (providedBytes.Length != expectedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
        {
            failureReason = "INVALID_SIGNATURE";
            return false;
        }

        var nowUnix = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
        if (expUnix <= nowUnix)
        {
            parsed = new PublicSnapshotToken(code, expUnix, providedSig);
            failureReason = "EXPIRED";
            return false;
        }

        parsed = new PublicSnapshotToken(code, expUnix, providedSig);
        failureReason = string.Empty;
        return true;
    }

    private static string ComputeSignature(string snapshotCode, long expUnix, string secret)
    {
        var keyBytes = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        var payload = Encoding.UTF8.GetBytes($"{snapshotCode}:{expUnix}");
        using var hmac = new HMACSHA256(keyBytes);
        var hash = hmac.ComputeHash(payload);
        return Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
