using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;

namespace DropshipOpsVN.Services;

/// <summary>
/// Tham số chi phí kênh bán thực tế Việt Nam 2025–2026 (Shopee Search, TikTok Affiliate, Ads Landing Page).
/// </summary>
public readonly record struct ChannelEconomics(
    decimal CommissionPct,
    decimal PaymentFeePct,
    decimal FixedOrderFeeVnd,
    decimal PiShipVnd,
    decimal AdsPct,
    decimal PackagingVnd,
    decimal SellerOutboundShipVnd,
    decimal ReturnShipCostVnd);

/// <summary>
/// Tính toán Unit Economics thực chiến TQ -> VN (1688, Tổng kho VN, Shopee Search, TikTok Affiliate, Ads Landing Page)
/// có tính đúng phí ship nội địa TQ chia theo lô mẫu, cước quốc tế 2025–2026, phí sàn thực tế và hoàn đơn COD.
/// </summary>
public class SourcingCalculatorService : ISourcingCalculatorService
{
    private const decimal DefaultCnyRate = 3550m;
    private const decimal DefaultReturnRatePct = 15m;
    private const decimal RetailIntlPerKgVnd = 26000m;
    private const decimal BulkIntlPerKgVnd = 18000m;
    private const decimal ContIntlPerKgVnd = 15000m;

    private readonly SourcingIntelligenceService _intelligence;

    public SourcingCalculatorService() : this(new SourcingIntelligenceService())
    {
    }

    public SourcingCalculatorService(SourcingIntelligenceService intelligence)
    {
        _intelligence = intelligence;
    }

    public SourcingEvalOptions NormalizeOptions(decimal? cnyRate, string? mode, string? channel, decimal? returnRatePct)
    {
        var rate = Math.Clamp(cnyRate ?? DefaultCnyRate, 2500m, 5000m);
        var ret = Math.Clamp(returnRatePct ?? DefaultReturnRatePct, 0m, 50m);

        var normMode = (mode ?? "retail").Trim().ToLowerInvariant() switch
        {
            "bulk" => "bulk",
            "vn_warehouse" => "vn_warehouse",
            _ => "retail"
        };

        var normChannel = (channel ?? "tiktok_affiliate").Trim().ToLowerInvariant() switch
        {
            "shopee_search" => "shopee_search",
            "ads_landing" => "ads_landing",
            _ => "tiktok_affiliate"
        };

        return new SourcingEvalOptions
        {
            CnyRate = rate,
            Mode = normMode,
            Channel = normChannel,
            ReturnRatePct = ret
        };
    }

    public static ChannelEconomics GetChannelEconomics(string category, string channel)
    {
        var normChannel = (channel ?? "tiktok_affiliate").Trim().ToLowerInvariant();
        if (normChannel == "ads_landing")
        {
            return new ChannelEconomics(
                CommissionPct: 0m,
                PaymentFeePct: 0.02m,
                FixedOrderFeeVnd: 0m,
                PiShipVnd: 0m,
                AdsPct: 0.26m,
                PackagingVnd: 0m,
                SellerOutboundShipVnd: 26000m,
                ReturnShipCostVnd: 28000m);
        }

        var cat = (category ?? string.Empty).Trim();
        var isAuto = ContainsAny(cat, "Ô tô", "Xe máy");
        var isTechOrLive = ContainsAny(cat, "Công nghệ", "Desk Setup", "Livestream", "Creator");
        var isDiy = ContainsAny(cat, "DIY", "Sửa chữa");
        var isCamping = ContainsAny(cat, "Cắm trại", "Outdoor");
        var isBaby = ContainsAny(cat, "Mẹ & Bé");
        var isPet = ContainsAny(cat, "Thú cưng");
        var isFashion = ContainsAny(cat, "Thời trang");
        var isBeauty = ContainsAny(cat, "Chăm sóc cá nhân", "Làm đẹp");
        var isHomeSportDecorStem = ContainsAny(cat, "Gia dụng", "Sức khỏe", "Thể thao", "Smart Home", "Decor", "STEM", "Giáo dục");

        if (normChannel == "shopee_search")
        {
            decimal fixedFee;
            if (isAuto) fixedFee = 0.035m;
            else if (isBaby || isDiy || isPet) fixedFee = 0.10m;
            else if (isTechOrLive || isCamping) fixedFee = 0.115m;
            else if (isHomeSportDecorStem) fixedFee = 0.13m;
            else if (isFashion) fixedFee = 0.135m;
            else if (isBeauty) fixedFee = 0.155m;
            else fixedFee = 0.14m; // Office / B2B / default

            return new ChannelEconomics(
                CommissionPct: fixedFee,
                PaymentFeePct: 0.06m,
                FixedOrderFeeVnd: 3000m,
                PiShipVnd: 2000m,
                AdsPct: 0.12m,
                PackagingVnd: 2000m,
                SellerOutboundShipVnd: 0m,
                ReturnShipCostVnd: 3000m); // PiShip covers 100% return shipping; 3,000đ inspection/packing return loss
        }

        // Default: tiktok_affiliate (2025–2026)
        decimal tiktokComm;
        if (isAuto) tiktokComm = 0.085m;
        else if (isTechOrLive) tiktokComm = 0.10m;
        else if (isDiy || isCamping) tiktokComm = 0.11m;
        else if (ContainsAny(cat, "Gia dụng", "Thú cưng", "Thể thao", "Sức khỏe", "Smart Home", "Decor")) tiktokComm = 0.12m;
        else if (isBeauty) tiktokComm = 0.15m;
        else tiktokComm = 0.14m; // Office / Fashion / Baby / STEM / B2B

        return new ChannelEconomics(
            CommissionPct: tiktokComm,
            PaymentFeePct: 0.06m, // Transaction fee effective 09/05/2026
            FixedOrderFeeVnd: 3000m, // Order processing fee effective 27/10/2025–2026
            PiShipVnd: 0m,
            AdsPct: 0.18m, // 10% KOC Affiliate + 8% GMV Max Ads/Voucher
            PackagingVnd: 2000m,
            SellerOutboundShipVnd: 0m,
            ReturnShipCostVnd: 18000m); // Non-mall return shipping weighted by return rate
    }

    public static (decimal PlatformAndAdsCostVnd, decimal ReturnLossVnd, decimal NetProfitVnd, decimal NetMarginPct) ComputeOrderEconomics(
        decimal orderLandedCostVnd,
        decimal salePriceVnd,
        ChannelEconomics econ,
        decimal returnRatePct)
    {
        var returnRate = Math.Clamp(returnRatePct, 0m, 50m) / 100m;
        var deliveredRate = 1m - returnRate;
        var platformFeePct = econ.CommissionPct + econ.PaymentFeePct;
        var platformFeePerDelivered = salePriceVnd * platformFeePct;
        var adsSpendPerOrder = salePriceVnd * econ.AdsPct;

        var returnShipLoss = econ.ReturnShipCostVnd * returnRate;
        var wastedAdsOnReturns = adsSpendPerOrder * returnRate;
        var wastedFulfillmentOnReturns = (econ.PackagingVnd + econ.PiShipVnd + econ.SellerOutboundShipVnd) * returnRate;
        var totalReturnLoss = Math.Round(returnShipLoss + wastedAdsOnReturns + wastedFulfillmentOnReturns, 0, MidpointRounding.AwayFromZero);

        var netProfit = Math.Round(
            (salePriceVnd - orderLandedCostVnd - platformFeePerDelivered - econ.FixedOrderFeeVnd) * deliveredRate
            - econ.PackagingVnd
            - econ.PiShipVnd
            - econ.SellerOutboundShipVnd
            - adsSpendPerOrder
            - returnShipLoss,
            0,
            MidpointRounding.AwayFromZero);

        var netMarginPct = salePriceVnd > 0m
            ? Math.Round((netProfit / salePriceVnd) * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        var platformAndAdsCost = Math.Round(
            (platformFeePerDelivered + econ.FixedOrderFeeVnd) * deliveredRate
            + econ.PackagingVnd
            + econ.PiShipVnd
            + econ.SellerOutboundShipVnd
            + adsSpendPerOrder,
            0,
            MidpointRounding.AwayFromZero);

        return (platformAndAdsCost, totalReturnLoss, netProfit, netMarginPct);
    }

    public SupplierOfferEvaluatedDto Evaluate(SupplierOffer offer, SourcingEvalOptions options)
    {
        var opt = NormalizeOptions(options.CnyRate, options.Mode, options.Channel, options.ReturnRatePct);

        int sampleUnits;
        decimal landedRetail;
        decimal landedBulk;
        decimal landedVnWarehouse;

        if (offer.LocalWholesaleVnd > 0 && offer.FactoryPriceCny <= 0)
        {
            sampleUnits = 1;
            landedRetail = Math.Round(offer.LocalWholesaleVnd, 0, MidpointRounding.AwayFromZero);
            landedBulk = Math.Round(offer.LocalWholesaleVnd * 0.90m, 0, MidpointRounding.AwayFromZero);
            landedVnWarehouse = landedRetail;
        }
        else
        {
            var goodsRetailVnd = offer.FactoryPriceCny * opt.CnyRate;
            sampleUnits = goodsRetailVnd >= 120000m
                ? Math.Clamp(offer.Moq, 3, 10)
                : (offer.Moq >= 20 ? Math.Min(offer.Moq, 50) : Math.Max(offer.Moq, 10));

            var cnShipRetailVnd = (offer.DomesticCnShipCny * opt.CnyRate) / sampleUnits;
            var intlRetailVnd = offer.WeightKg * RetailIntlPerKgVnd;
            var agentFeeRetailVnd = (goodsRetailVnd + cnShipRetailVnd) * 0.02m;
            landedRetail = Math.Round(goodsRetailVnd + cnShipRetailVnd + intlRetailVnd + agentFeeRetailVnd, 0, MidpointRounding.AwayFromZero);

            var bulkUnits = Math.Max(offer.Moq, 200);
            var goodsBulkVnd = offer.FactoryPriceCny * 0.88m * opt.CnyRate;
            var cnShipBulkVnd = (Math.Max(offer.DomesticCnShipCny, 10m) * opt.CnyRate) / bulkUnits;
            var intlBulkVnd = offer.WeightKg * BulkIntlPerKgVnd;
            var agentFeeBulkVnd = (goodsBulkVnd + cnShipBulkVnd) * 0.01m;
            landedBulk = Math.Round(goodsBulkVnd + cnShipBulkVnd + intlBulkVnd + agentFeeBulkVnd, 0, MidpointRounding.AwayFromZero);

            if (offer.LocalWholesaleVnd > 0)
            {
                landedVnWarehouse = Math.Round(offer.LocalWholesaleVnd, 0, MidpointRounding.AwayFromZero);
            }
            else
            {
                var intlContVnd = offer.WeightKg * ContIntlPerKgVnd;
                landedVnWarehouse = Math.Round(goodsBulkVnd + cnShipBulkVnd + intlContVnd + agentFeeBulkVnd, 0, MidpointRounding.AwayFromZero);
            }
        }

        var activeLanded = opt.Mode switch
        {
            "bulk" => landedBulk,
            "vn_warehouse" => landedVnWarehouse,
            _ => landedRetail
        };

        var salePrice = offer.TargetSalePriceVnd > 0
            ? offer.TargetSalePriceVnd
            : (offer.MarketPriceTikTokVn > 0 ? offer.MarketPriceTikTokVn : 1m);

        var priceMultiple = activeLanded > 0
            ? Math.Round(salePrice / activeLanded, 2, MidpointRounding.AwayFromZero)
            : 0m;

        var grossMarginPct = salePrice > 0
            ? Math.Round(((salePrice - activeLanded) / salePrice) * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        var econ = GetChannelEconomics(offer.Category, opt.Channel);
        var (_, totalReturnLossPerOrder, netProfit, netMarginPct) =
            ComputeOrderEconomics(activeLanded, salePrice, econ, opt.ReturnRatePct);

        var marketGap = Math.Round(offer.MarketPriceTikTokVn - activeLanded, 0, MidpointRounding.AwayFromZero);
        var (verdict, reason) = DetermineVerdict(offer, opt, activeLanded, landedBulk, salePrice, priceMultiple, netProfit, netMarginPct);

        var dto = new SupplierOfferEvaluatedDto
        {
            Id = offer.Id,
            SkuCode = offer.SkuCode,
            ProductName = offer.ProductName,
            Category = offer.Category,
            SubNiche = offer.SubNiche,
            SourcePlatform = offer.SourcePlatform,
            SupplierName = offer.SupplierName,
            SupplierRegion = offer.SupplierRegion,
            BadgeTier = offer.BadgeTier,
            TrustScore = offer.TrustScore,
            YearsInBusiness = offer.YearsInBusiness,
            RepeatBuyerRatePct = offer.RepeatBuyerRatePct,
            Moq = offer.Moq,
            FactoryPriceCny = offer.FactoryPriceCny,
            DomesticCnShipCny = offer.DomesticCnShipCny,
            LocalWholesaleVnd = offer.LocalWholesaleVnd,
            WeightKg = offer.WeightKg,
            MarketPriceTikTokVn = offer.MarketPriceTikTokVn,
            TargetSalePriceVnd = offer.TargetSalePriceVnd,
            SearchKeywordCn = offer.SearchKeywordCn,
            SourceUrl = offer.SourceUrl,
            TikTokBenchmarkUrl = offer.TikTokBenchmarkUrl,
            CostDownStrategy = offer.CostDownStrategy,
            ComboIdea = offer.ComboIdea,
            IsRedOceanTrap = offer.IsRedOceanTrap,
            Notes = offer.Notes,
            UpdatedAt = offer.UpdatedAt,
            LandedCostRetailVnd = landedRetail,
            LandedCostBulkVnd = landedBulk,
            ActiveLandedCostVnd = activeLanded,
            PriceMultiple = priceMultiple,
            GrossMarginPct = grossMarginPct,
            NetProfitVnd = netProfit,
            NetMarginPct = netMarginPct,
            MarketGapVnd = marketGap,
            ReturnLossPerOrderVnd = totalReturnLossPerOrder,
            Verdict = verdict,
            VerdictReason = reason,
            PlatformFeePctApplied = Math.Round((econ.CommissionPct + econ.PaymentFeePct) * 100m, 2, MidpointRounding.AwayFromZero),
            FixedOrderFeeVnd = econ.FixedOrderFeeVnd,
            SampleOrderQtyUsed = sampleUnits
        };

        _intelligence.EnrichOffer(offer, dto, opt);
        return dto;
    }

    private static bool ContainsAny(string source, params string[] terms)
        => terms.Any(t => source.Contains(t, StringComparison.OrdinalIgnoreCase));

    private static (string Verdict, string Reason) DetermineVerdict(
        SupplierOffer offer,
        SourcingEvalOptions opt,
        decimal activeLanded,
        decimal landedBulk,
        decimal salePrice,
        decimal priceMultiple,
        decimal netProfit,
        decimal netMarginPct)
    {
        if (offer.IsRedOceanTrap)
        {
            return ("LOẠI", "Bẫy đại dương đỏ: hàng phổ thông giá vốn hoặc phí sàn 3.000đ/đơn ăn mòn biên lợi nhuận khi bán lẻ 1 đơn vị.");
        }

        if (netProfit <= 0 || activeLanded >= salePrice || (netMarginPct < 5m && landedBulk > salePrice * 0.65m))
        {
            return ("LOẠI", "Lãi ròng âm hoặc giá vốn quá cao so với giá bán mục tiêu sau khi trừ phí sàn 2026, 3.000đ hạ tầng, Ads và hoàn đơn.");
        }

        var requiredMultiple = opt.Channel == "ads_landing" ? 2.35m : 1.95m;
        if (netMarginPct >= 15m && priceMultiple >= requiredMultiple)
        {
            return ("NÊN LÀM", $"Đạt chuẩn sống còn VN: biên ròng {netMarginPct:0.0}% (>=15%), hệ số giá {priceMultiple:0.00}x.");
        }

        return (
            "COMBO / GOM LÔ",
            opt.Mode == "retail"
                ? $"Biên nhập lẻ {netMarginPct:0.0}% còn mỏng; hãy chuyển Lô >500kg hoặc đóng Combo tăng AOV để vượt ngưỡng 15%."
                : $"Biên {netMarginPct:0.0}% chưa tối ưu; cần ghép Combo hoặc đàm phán OEM trắng giảm thêm 10-15% giá xưởng."
        );
    }
}
