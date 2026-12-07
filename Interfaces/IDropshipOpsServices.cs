using DropshipOpsVN.Models;

namespace DropshipOpsVN.Interfaces;

/// <summary>Kiểm tra an toàn URL chống SSRF cho liên kết nguồn hàng và tích hợp ngoài.</summary>
public interface IUrlSafetyValidator
{
    Task<(bool IsSafe, string? Reason)> ValidatePublicHttpUrlAsync(string? rawUrl, CancellationToken ct = default);
    Task<(bool IsSafe, string? Reason)> ValidatePublicHostAsync(string? rawHost, CancellationToken ct = default);
}

/// <summary>Dịch vụ tính toán Unit Economics TQ-VN (Landed Cost, lãi ròng, hệ số giá và kết luận) cho nguồn hàng 1688/TikTok.</summary>
public interface ISourcingCalculatorService
{
    SourcingEvalOptions NormalizeOptions(decimal? cnyRate, string? mode, string? channel, decimal? returnRatePct);
    SupplierOfferEvaluatedDto Evaluate(SupplierOffer offer, SourcingEvalOptions options);
}
