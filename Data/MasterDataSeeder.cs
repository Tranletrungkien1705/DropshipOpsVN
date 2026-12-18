using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Data;

/// <summary>
/// Nạp dữ liệu chuẩn hóa idempotent cho 10 bảng Master Data Dropshipping Việt Nam 2026.
/// </summary>
public static class MasterDataSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        await SeedCategoriesAsync(db, now, ct);
        await SeedSuppliersAsync(db, now, ct);
        await SeedProductsAsync(db, now, ct);
        await SeedProductImagesAsync(db, now, ct);
        await SeedWarehousesAsync(db, now, ct);
        await SeedSalesChannelsAsync(db, now, ct);
        await SeedCustomersAsync(db, now, ct);
        await SeedKocCreatorsAsync(db, now, ct);
        await SeedPriceCombosAsync(db, now, ct);
        await SeedTaxFxRulesAsync(db, now, ct);
        await SeedReturnSlaTemplatesAsync(db, now, ct);
    }

    private static async Task SeedCategoriesAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterCategories.AsNoTracking().Select(x => x.CategoryCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterCategory>
        {
            new() { CategoryCode = "CAT-OFF", CategoryName = "Vật dụng văn phòng", TikTokFeePct = 11.5m, ShopeeFeePct = 13.5m, LazadaFeePct = 12.0m, VatRatePct = 8m, DefaultCodReturnPct = 10m, MinSafeMarginPct = 15m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-TECH", CategoryName = "Công nghệ & Desk Setup", TikTokFeePct = 10.5m, ShopeeFeePct = 12.5m, LazadaFeePct = 11.5m, VatRatePct = 8m, DefaultCodReturnPct = 11m, MinSafeMarginPct = 16m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-HOME", CategoryName = "Gia dụng thông minh", TikTokFeePct = 12.0m, ShopeeFeePct = 14.0m, LazadaFeePct = 13.0m, VatRatePct = 8m, DefaultCodReturnPct = 13m, MinSafeMarginPct = 16m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-CARE", CategoryName = "Chăm sóc cá nhân", TikTokFeePct = 14.5m, ShopeeFeePct = 21.5m, LazadaFeePct = 15.5m, VatRatePct = 10m, DefaultCodReturnPct = 14m, MinSafeMarginPct = 20m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-AUTO", CategoryName = "Phụ kiện Ô tô & Du lịch", TikTokFeePct = 9.0m, ShopeeFeePct = 9.5m, LazadaFeePct = 9.5m, VatRatePct = 8m, DefaultCodReturnPct = 9m, MinSafeMarginPct = 15m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-PET", CategoryName = "Thú cưng & Học tập", TikTokFeePct = 12.0m, ShopeeFeePct = 13.5m, LazadaFeePct = 12.5m, VatRatePct = 8m, DefaultCodReturnPct = 11m, MinSafeMarginPct = 15m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-MOM", CategoryName = "Mẹ & Bé", TikTokFeePct = 11.0m, ShopeeFeePct = 12.5m, LazadaFeePct = 11.5m, VatRatePct = 8m, DefaultCodReturnPct = 10m, MinSafeMarginPct = 17m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-SPORT", CategoryName = "Sức khỏe & Thể thao", TikTokFeePct = 12.5m, ShopeeFeePct = 14.5m, LazadaFeePct = 13.0m, VatRatePct = 8m, DefaultCodReturnPct = 12m, MinSafeMarginPct = 16m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-FASH", CategoryName = "Thời trang & Phụ kiện (Không size)", TikTokFeePct = 14.0m, ShopeeFeePct = 16.5m, LazadaFeePct = 15.0m, VatRatePct = 8m, DefaultCodReturnPct = 16m, MinSafeMarginPct = 18m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-DECOR", CategoryName = "Smart Home & Decor", TikTokFeePct = 11.5m, ShopeeFeePct = 13.0m, LazadaFeePct = 12.5m, VatRatePct = 8m, DefaultCodReturnPct = 11m, MinSafeMarginPct = 16m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-CAMP", CategoryName = "Cắm trại & Outdoor", TikTokFeePct = 10.5m, ShopeeFeePct = 11.5m, LazadaFeePct = 11.0m, VatRatePct = 8m, DefaultCodReturnPct = 9m, MinSafeMarginPct = 15m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-DIY", CategoryName = "Dụng cụ DIY & Sửa chữa", TikTokFeePct = 10.0m, ShopeeFeePct = 11.0m, LazadaFeePct = 10.5m, VatRatePct = 8m, DefaultCodReturnPct = 8m, MinSafeMarginPct = 15m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-LIVE", CategoryName = "Thiết bị Livestream & Creator", TikTokFeePct = 11.0m, ShopeeFeePct = 12.5m, LazadaFeePct = 11.5m, VatRatePct = 10m, DefaultCodReturnPct = 10m, MinSafeMarginPct = 18m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-B2B", CategoryName = "Quà tặng Doanh nghiệp B2B", TikTokFeePct = 8.0m, ShopeeFeePct = 9.0m, LazadaFeePct = 8.5m, VatRatePct = 8m, DefaultCodReturnPct = 3m, MinSafeMarginPct = 20m, IsActive = true, UpdatedAtUtc = now },
            new() { CategoryCode = "CAT-STEM", CategoryName = "Đồ chơi Giáo dục & STEM", TikTokFeePct = 11.5m, ShopeeFeePct = 13.0m, LazadaFeePct = 12.0m, VatRatePct = 8m, DefaultCodReturnPct = 10m, MinSafeMarginPct = 16m, IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.CategoryCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterCategories.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedSuppliersAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterSuppliers.AsNoTracking().Select(x => x.SupplierCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterSupplier>
        {
            new() { SupplierCode = "SUP-SZ-OPT", SupplierName = "Shenzhen Optics & Desk Light Co.", Platform = "1688", ClusterRegion = "Thâm Quyến (Quảng Đông)", Badge = "Đầu Trâu 1688", Rating = 4.9m, YearsActive = 7, RepeatBuyerPct = 42m, MoqUnits = 10, LeadTimeDays = 7, DefectRatePct = 0.8m, ContactChannel = "WeChat: sz_optics_oem", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-SZ-GAN", SupplierName = "Shenzhen Qi2 FastCharge Factory", Platform = "1688", ClusterRegion = "Thâm Quyến (Quảng Đông)", Badge = "Đầu Trâu 1688", Rating = 4.9m, YearsActive = 6, RepeatBuyerPct = 39m, MoqUnits = 20, LeadTimeDays = 6, DefectRatePct = 0.9m, ContactChannel = "WeChat: qi2_factory_sz", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-YW-PET", SupplierName = "Yiwu PetCare Smart Appliance", Platform = "1688", ClusterRegion = "Nghĩa Ô (Chiết Giang)", Badge = "Xưởng Thực Lực", Rating = 4.8m, YearsActive = 5, RepeatBuyerPct = 36m, MoqUnits = 12, LeadTimeDays = 8, DefectRatePct = 1.1m, ContactChannel = "WeChat: yiwu_pet_steam", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-GZ-CARE", SupplierName = "Guangzhou CareTech EMS Lab", Platform = "1688", ClusterRegion = "Quảng Châu (Quảng Đông)", Badge = "Đầu Trâu 1688", Rating = 4.8m, YearsActive = 8, RepeatBuyerPct = 41m, MoqUnits = 15, LeadTimeDays = 7, DefectRatePct = 1.0m, ContactChannel = "WeChat: gz_caretech", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-YW-GIFT", SupplierName = "Yiwu Corporate Gift & Stationary", Platform = "1688", ClusterRegion = "Nghĩa Ô (Chiết Giang)", Badge = "Xưởng Thực Lực", Rating = 4.7m, YearsActive = 9, RepeatBuyerPct = 45m, MoqUnits = 30, LeadTimeDays = 9, DefectRatePct = 0.7m, ContactChannel = "WeChat: yw_gift_b2b", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-NB-HOME", SupplierName = "Ningbo Smart Home Vacuum Mfg", Platform = "1688", ClusterRegion = "Ninh Ba (Chiết Giang)", Badge = "Đầu Trâu 1688", Rating = 4.9m, YearsActive = 6, RepeatBuyerPct = 38m, MoqUnits = 10, LeadTimeDays = 8, DefectRatePct = 1.3m, ContactChannel = "WeChat: ningbo_smart_vac", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-DG-AUTO", SupplierName = "Dongguan AutoTech & Travel OEM", Platform = "1688", ClusterRegion = "Đông Quản (Quảng Đông)", Badge = "Xưởng Thực Lực", Rating = 4.8m, YearsActive = 5, RepeatBuyerPct = 34m, MoqUnits = 10, LeadTimeDays = 7, DefectRatePct = 1.1m, ContactChannel = "WeChat: dg_autotech", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-TB-TREND", SupplierName = "Taobao Desk & Creator Trend Hub", Platform = "Taobao", ClusterRegion = "Hàng Châu (Chiết Giang)", Badge = "Shop Taobao Mall", Rating = 4.7m, YearsActive = 4, RepeatBuyerPct = 29m, MoqUnits = 1, LeadTimeDays = 5, DefectRatePct = 1.5m, ContactChannel = "Alipay: tb_creator_hub", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-TB-DECOR", SupplierName = "Taobao Ambient Lighting Studio", Platform = "Taobao", ClusterRegion = "Trung Sơn (Quảng Đông)", Badge = "Shop Taobao Vương Miện", Rating = 4.8m, YearsActive = 5, RepeatBuyerPct = 31m, MoqUnits = 2, LeadTimeDays = 6, DefectRatePct = 1.4m, ContactChannel = "Alipay: tb_ambient_zs", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-TB-FASH", SupplierName = "Taobao Minimalist Bag & Wallet", Platform = "Taobao", ClusterRegion = "Quảng Châu (Quảng Đông)", Badge = "Shop Taobao Mall", Rating = 4.6m, YearsActive = 3, RepeatBuyerPct = 27m, MoqUnits = 2, LeadTimeDays = 5, DefectRatePct = 1.8m, ContactChannel = "WeChat: tb_minibag_gz", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-SZ-LIVE", SupplierName = "Shenzhen Mic & Gimbal Pro OEM", Platform = "1688", ClusterRegion = "Thâm Quyến (Quảng Đông)", Badge = "Đầu Trâu 1688", Rating = 4.9m, YearsActive = 6, RepeatBuyerPct = 44m, MoqUnits = 5, LeadTimeDays = 6, DefectRatePct = 0.6m, ContactChannel = "WeChat: sz_mic_gimbal", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-ZS-DIY", SupplierName = "Yongkang Precision Cordless Tool", Platform = "1688", ClusterRegion = "Vĩnh Khang (Chiết Giang)", Badge = "Xưởng Thực Lực", Rating = 4.7m, YearsActive = 7, RepeatBuyerPct = 35m, MoqUnits = 8, LeadTimeDays = 8, DefectRatePct = 1.6m, ContactChannel = "WeChat: yk_tool_oem", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-ST-TOY", SupplierName = "Shantou STEM Robotics Factory", Platform = "1688", ClusterRegion = "Sán Đầu (Quảng Đông)", Badge = "Đầu Trâu 1688", Rating = 4.8m, YearsActive = 8, RepeatBuyerPct = 37m, MoqUnits = 15, LeadTimeDays = 9, DefectRatePct = 1.2m, ContactChannel = "WeChat: st_stem_edu", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-VN-HCM", SupplierName = "Tổng Kho Gia Dụng & Phụ Kiện Thủ Đức", Platform = "Tổng kho VN", ClusterRegion = "TP. Thủ Đức, TP.HCM", Badge = "Top Kho VN", Rating = 4.8m, YearsActive = 5, RepeatBuyerPct = 48m, MoqUnits = 5, LeadTimeDays = 1, DefectRatePct = 0.9m, ContactChannel = "Zalo: 090***201 (Kho HCM)", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-VN-HN", SupplierName = "Tổng Kho Thiết Bị Số Long Biên", Platform = "Tổng kho VN", ClusterRegion = "Long Biên, Hà Nội", Badge = "Top Kho VN", Rating = 4.7m, YearsActive = 4, RepeatBuyerPct = 43m, MoqUnits = 5, LeadTimeDays = 1, DefectRatePct = 1.0m, ContactChannel = "Zalo: 091***308 (Kho HN)", IsActive = true, UpdatedAtUtc = now },
            new() { SupplierCode = "SUP-VN-B2B", SupplierName = "Xưởng Khắc Laser & Quà Tặng Bình Tân", Platform = "Tổng kho VN", ClusterRegion = "Bình Tân, TP.HCM", Badge = "Top Kho VN", Rating = 4.9m, YearsActive = 6, RepeatBuyerPct = 52m, MoqUnits = 20, LeadTimeDays = 2, DefectRatePct = 0.5m, ContactChannel = "Zalo: 098***512 (B2B)", IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.SupplierCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterSuppliers.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedProductsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterProducts.AsNoTracking().Select(x => x.SkuCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterProduct>
        {
            new() { SkuCode = "OFF-LIGHTBAR-PRO", ProductName = "Đèn treo màn hình cảm ứng chống chói + Remote xoay", VariantName = "Đen Nhôm / Pro RGB+CRI95", CategoryCode = "CAT-OFF", SupplierCode = "SUP-SZ-OPT", Barcode = "8938501200011", WeightKg = 0.42m, DimensionsCm = "46x11x6", HsCode = "9405.42.90", BaseCostVnd = 148000m, WholesaleCostVnd = 128000m, RetailPriceVnd = 449000m, MinMarginPct = 24m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "TECH-QI2-3IN1", ProductName = "Đế sạc không dây Qi2 3-in-1 gập gọn từ tính", VariantName = "Xám Titan / 15W Qi2", CategoryCode = "CAT-TECH", SupplierCode = "SUP-SZ-GAN", Barcode = "8938501200028", WeightKg = 0.28m, DimensionsCm = "12x10x5", HsCode = "8504.40.90", BaseCostVnd = 185000m, WholesaleCostVnd = 162000m, RetailPriceVnd = 549000m, MinMarginPct = 25m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "PET-STEAM-BRUSH", ProductName = "Lược chải lông hơi nước 3-in-1 cho chó mèo", VariantName = "Kem Sữa / Đầu Silicon", CategoryCode = "CAT-PET", SupplierCode = "SUP-YW-PET", Barcode = "8938501200035", WeightKg = 0.22m, DimensionsCm = "18x10x6", HsCode = "8516.79.90", BaseCostVnd = 48000m, WholesaleCostVnd = 39000m, RetailPriceVnd = 179000m, MinMarginPct = 22m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "CARE-EMS-NECK", ProductName = "Máy massage cổ xung điện EMS chườm ấm 42°C", VariantName = "Trắng Ngọc / 6 Chế độ", CategoryCode = "CAT-CARE", SupplierCode = "SUP-GZ-CARE", Barcode = "8938501200042", WeightKg = 0.31m, DimensionsCm = "17x15x6", HsCode = "9019.10.10", BaseCostVnd = 128000m, WholesaleCostVnd = 109000m, RetailPriceVnd = 389000m, MinMarginPct = 21m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "OFF-B2B-GIFTSET", ProductName = "Bộ quà tặng doanh nghiệp Sổ da PU + Bút ký + Bình nhiệt", VariantName = "Xanh Navy / Khắc Laser", CategoryCode = "CAT-B2B", SupplierCode = "SUP-YW-GIFT", Barcode = "8938501200059", WeightKg = 0.68m, DimensionsCm = "28x22x7", HsCode = "9608.10.90", BaseCostVnd = 115000m, WholesaleCostVnd = 96000m, RetailPriceVnd = 349000m, MinMarginPct = 26m, SubLabelStatus = "Đạt chuẩn NĐ 43", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "OFF-TRAP-PEN", ProductName = "Bút gel văn phòng 0.5mm (lẻ 1 cây — cần ghép Combo)", VariantName = "Mực Đen / Lẻ 1 cây", CategoryCode = "CAT-OFF", SupplierCode = "SUP-YW-GIFT", Barcode = "8938501200066", WeightKg = 0.02m, DimensionsCm = "15x2x2", HsCode = "9608.10.90", BaseCostVnd = 4800m, WholesaleCostVnd = 2800m, RetailPriceVnd = 5000m, MinMarginPct = 15m, SubLabelStatus = "Cần ghép Combo B2B", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "HOME-SEALER-PRO", ProductName = "Máy hàn miệng túi hút chân không 2-in-1 sạc Type-C", VariantName = "Trắng Xám / 60kPa", CategoryCode = "CAT-HOME", SupplierCode = "SUP-NB-HOME", Barcode = "8938501200073", WeightKg = 0.45m, DimensionsCm = "36x9x6", HsCode = "8422.30.00", BaseCostVnd = 98000m, WholesaleCostVnd = 82000m, RetailPriceVnd = 299000m, MinMarginPct = 20m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "AUTO-VAC-BLOW", ProductName = "Máy hút bụi & thổi khí mini không dây 16000Pa", VariantName = "Đen Carbon / Brushless", CategoryCode = "CAT-AUTO", SupplierCode = "SUP-DG-AUTO", Barcode = "8938501200080", WeightKg = 0.52m, DimensionsCm = "24x16x8", HsCode = "8508.11.00", BaseCostVnd = 175000m, WholesaleCostVnd = 148000m, RetailPriceVnd = 499000m, MinMarginPct = 23m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "TECH-GAN-65W", ProductName = "Củ sạc nhanh GaN 65W 3 cổng (2C1A) gập chân", VariantName = "Đen Nhám / PD3.0", CategoryCode = "CAT-TECH", SupplierCode = "SUP-SZ-GAN", Barcode = "8938501200097", WeightKg = 0.19m, DimensionsCm = "10x8x4", HsCode = "8504.40.90", BaseCostVnd = 132000m, WholesaleCostVnd = 114000m, RetailPriceVnd = 369000m, MinMarginPct = 21m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "LIVE-MIC-2RX", ProductName = "Micro thu âm không dây 2TX-1RX lọc ồn ANC cho TikTok", VariantName = "Type-C + Lightning", CategoryCode = "CAT-LIVE", SupplierCode = "SUP-SZ-LIVE", Barcode = "8938501200103", WeightKg = 0.16m, DimensionsCm = "12x9x4", HsCode = "8518.10.90", BaseCostVnd = 145000m, WholesaleCostVnd = 122000m, RetailPriceVnd = 429000m, MinMarginPct = 24m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "DECOR-SUNSET-RGB", ProductName = "Đèn chiếu hoàng hôn & cực quang App Bluetooth", VariantName = "16 Màu / Chân Nhôm", CategoryCode = "CAT-DECOR", SupplierCode = "SUP-TB-DECOR", Barcode = "8938501200110", WeightKg = 0.34m, DimensionsCm = "18x12x10", HsCode = "9405.42.90", BaseCostVnd = 68000m, WholesaleCostVnd = 54000m, RetailPriceVnd = 219000m, MinMarginPct = 20m, SubLabelStatus = "Đạt chuẩn NĐ 43", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "MOM-WARMER-PORT", ProductName = "Máy hâm sữa di động không dây chuẩn nhiệt 37-55°C", VariantName = "Hồng Pastel / Pin 5000mAh", CategoryCode = "CAT-MOM", SupplierCode = "SUP-VN-HCM", Barcode = "8938501200127", WeightKg = 0.38m, DimensionsCm = "14x10x10", HsCode = "8516.79.90", BaseCostVnd = 158000m, WholesaleCostVnd = 136000m, RetailPriceVnd = 469000m, MinMarginPct = 22m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "SPORT-BAND-PRO", ProductName = "Bộ 5 dây kháng lực tập mông đùi & vai tại nhà", VariantName = "Set 5 mức / Túi lưới", CategoryCode = "CAT-SPORT", SupplierCode = "SUP-VN-HN", Barcode = "8938501200134", WeightKg = 0.25m, DimensionsCm = "20x15x4", HsCode = "9506.91.00", BaseCostVnd = 42000m, WholesaleCostVnd = 33000m, RetailPriceVnd = 159000m, MinMarginPct = 21m, SubLabelStatus = "Đạt chuẩn NĐ 43", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "FASH-SLING-TECH", ProductName = "Túi đeo chéo chống nước khóa từ tính phong cách Techwear", VariantName = "Đen Đậm / Vải Oxford", CategoryCode = "CAT-FASH", SupplierCode = "SUP-TB-FASH", Barcode = "8938501200141", WeightKg = 0.36m, DimensionsCm = "28x16x8", HsCode = "4202.92.90", BaseCostVnd = 95000m, WholesaleCostVnd = 79000m, RetailPriceVnd = 289000m, MinMarginPct = 20m, SubLabelStatus = "Đạt chuẩn NĐ 43", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "CAMP-FAN-LED", ProductName = "Quạt tích điện kiêm đèn lều cắm trại 10000mAh", VariantName = "Xanh Rêu / Kèm Tripod", CategoryCode = "CAT-CAMP", SupplierCode = "SUP-NB-HOME", Barcode = "8938501200158", WeightKg = 0.58m, DimensionsCm = "22x20x11", HsCode = "8414.59.49", BaseCostVnd = 142000m, WholesaleCostVnd = 120000m, RetailPriceVnd = 399000m, MinMarginPct = 21m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "DIY-SCREW-48", ProductName = "Bộ tua vít điện chính xác 48 đầu nam châm hợp kim S2", VariantName = "Xám Nhôm / USB-C", CategoryCode = "CAT-DIY", SupplierCode = "SUP-ZS-DIY", Barcode = "8938501200165", WeightKg = 0.32m, DimensionsCm = "21x9x4", HsCode = "8467.29.00", BaseCostVnd = 135000m, WholesaleCostVnd = 112000m, RetailPriceVnd = 379000m, MinMarginPct = 22m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "STEM-SOLAR-12", ProductName = "Bộ lắp ghép Robot năng lượng mặt trời 12-in-1 STEM", VariantName = "Hộp Màu / 190 Chi tiết", CategoryCode = "CAT-STEM", SupplierCode = "SUP-ST-TOY", Barcode = "8938501200172", WeightKg = 0.44m, DimensionsCm = "26x20x7", HsCode = "9503.00.99", BaseCostVnd = 78000m, WholesaleCostVnd = 64000m, RetailPriceVnd = 249000m, MinMarginPct = 21m, SubLabelStatus = "Đạt chuẩn CR/NĐ 43", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "TECH-STAND-ALU", ProductName = "Giá đỡ Laptop hợp kim nhôm xoay 360° tản nhiệt", VariantName = "Bạc / Chịu tải 10kg", CategoryCode = "CAT-TECH", SupplierCode = "SUP-TB-TREND", Barcode = "8938501200189", WeightKg = 0.72m, DimensionsCm = "26x23x5", HsCode = "7616.99.90", BaseCostVnd = 118000m, WholesaleCostVnd = 98000m, RetailPriceVnd = 339000m, MinMarginPct = 20m, SubLabelStatus = "Đạt chuẩn NĐ 43", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "HOME-DISPENSER", ProductName = "Máy nhả xà phòng tạo bọt cảm ứng không chạm IPX5", VariantName = "Trắng Sứ / 350ml", CategoryCode = "CAT-HOME", SupplierCode = "SUP-VN-HCM", Barcode = "8938501200196", WeightKg = 0.34m, DimensionsCm = "19x10x9", HsCode = "8424.89.90", BaseCostVnd = 74000m, WholesaleCostVnd = 61000m, RetailPriceVnd = 229000m, MinMarginPct = 21m, SubLabelStatus = "Đạt chuẩn NĐ 43 + QR", IsActive = true, UpdatedAtUtc = now },
            new() { SkuCode = "AUTO-HUD-GPS", ProductName = "Màn hình hiển thị tốc độ kính lái HUD GPS đa năng", VariantName = "LED Xanh / Cắm tẩu USB", CategoryCode = "CAT-AUTO", SupplierCode = "SUP-DG-AUTO", Barcode = "8938501200202", WeightKg = 0.21m, DimensionsCm = "13x10x5", HsCode = "9031.80.90", BaseCostVnd = 112000m, WholesaleCostVnd = 95000m, RetailPriceVnd = 329000m, MinMarginPct = 22m, SubLabelStatus = "Đạt chuẩn NĐ 43", IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.SkuCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterProducts.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    // Ngành -> (màu đầu, màu cuối, biểu tượng). Ngành lạ dùng mặc định.
    private static readonly Dictionary<string, (string C1, string C2, string Icon)> CategoryArt = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CAT-OFF"] = ("#0ea5e9", "#1e3a8a", "💡"),
        ["CAT-TECH"] = ("#6366f1", "#111827", "🔌"),
        ["CAT-HOME"] = ("#14b8a6", "#134e4a", "🏠"),
        ["CAT-CARE"] = ("#f472b6", "#9d174d", "💆"),
        ["CAT-AUTO"] = ("#f59e0b", "#7c2d12", "🚗"),
        ["CAT-PET"] = ("#fb923c", "#9a3412", "🐾"),
        ["CAT-B2B"] = ("#475569", "#0f172a", "🎁"),
        ["CAT-LIVE"] = ("#ef4444", "#7f1d1d", "🎙️"),
        ["CAT-DECOR"] = ("#a855f7", "#4c1d95", "🌅"),
        ["CAT-MOM"] = ("#f9a8d4", "#be185d", "🍼"),
        ["CAT-SPORT"] = ("#22c55e", "#14532d", "🏋️"),
        ["CAT-FASH"] = ("#374151", "#030712", "👜"),
        ["CAT-CAMP"] = ("#65a30d", "#1a2e05", "⛺"),
        ["CAT-DIY"] = ("#eab308", "#713f12", "🔧"),
        ["CAT-STEM"] = ("#06b6d4", "#164e63", "🤖"),
    };

    private static string BuildProductSvg(string sku, string category)
    {
        var (c1, c2, icon) = CategoryArt.TryGetValue(category, out var a) ? a : ("#00703c", "#0e223d", "📦");
        var label = System.Security.SecurityElement.Escape(sku) ?? string.Empty;
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 320 320\"><defs><linearGradient id=\"g\" x1=\"0\" y1=\"0\" x2=\"1\" y2=\"1\"><stop offset=\"0\" stop-color=\"{c1}\"/><stop offset=\"1\" stop-color=\"{c2}\"/></linearGradient></defs>"
             + "<rect width=\"320\" height=\"320\" rx=\"36\" fill=\"url(#g)\"/><circle cx=\"160\" cy=\"140\" r=\"92\" fill=\"#ffffff\" fill-opacity=\".16\"/>"
             + $"<text x=\"160\" y=\"176\" font-size=\"104\" text-anchor=\"middle\">{icon}</text>"
             + $"<text x=\"160\" y=\"280\" font-size=\"22\" font-family=\"Arial,sans-serif\" font-weight=\"700\" fill=\"#ffffff\" text-anchor=\"middle\">{label}</text></svg>";
    }

    /// <summary>Gán ảnh SVG theo ngành cho SKU chưa có ImageUrl (lưu vào MediaAssets, idempotent).</summary>
    private static async Task SeedProductImagesAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var missing = await db.MasterProducts.Where(x => x.ImageUrl == "" || x.ImageUrl == null).ToListAsync(ct);
        if (missing.Count == 0) return;

        foreach (var p in missing)
        {
            var asset = new MediaAsset
            {
                OwnerType = "sku",
                OwnerId = p.SkuCode,
                ContentType = "image/svg+xml",
                Base64Data = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(BuildProductSvg(p.SkuCode, p.CategoryCode))),
                UpdatedAtUtc = now
            };
            db.MediaAssets.Add(asset);
            p.ImageUrl = "/api/v1/media/" + asset.Id;
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedWarehousesAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterWarehouses.AsNoTracking().Select(x => x.Code).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterWarehouse>
        {
            new() { Code = "WH-CN-PX", Name = "Kho gom Bằng Tường (Quảng Tây)", Type = "Kho TQ", Location = "Pingxiang, Guangxi, TQ", FreightRatePerKgVnd = 14000m, BaseDomesticFeeVnd = 0m, ReturnFeeVnd = 0m, AvgTransitDays = 2, CapacityUnits = 25000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "WH-CN-GZ", Name = "Kho gom Quảng Châu - Phật Sơn", Type = "Kho TQ", Location = "Baiyun, Guangzhou, TQ", FreightRatePerKgVnd = 16500m, BaseDomesticFeeVnd = 0m, ReturnFeeVnd = 0m, AvgTransitDays = 3, CapacityUnits = 30000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "WH-CN-YW", Name = "Kho gom Nghĩa Ô (Chiết Giang)", Type = "Kho TQ", Location = "Yiwu, Zhejiang, TQ", FreightRatePerKgVnd = 18500m, BaseDomesticFeeVnd = 0m, ReturnFeeVnd = 0m, AvgTransitDays = 4, CapacityUnits = 22000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "WH-VN-HCM", Name = "Kho Fulfillment Thủ Đức (HCM)", Type = "Kho VN", Location = "TP. Thủ Đức, TP. Hồ Chí Minh", FreightRatePerKgVnd = 0m, BaseDomesticFeeVnd = 3500m, ReturnFeeVnd = 0m, AvgTransitDays = 1, CapacityUnits = 40000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "WH-VN-HN", Name = "Kho Fulfillment Long Biên (HN)", Type = "Kho VN", Location = "Long Biên, Hà Nội", FreightRatePerKgVnd = 0m, BaseDomesticFeeVnd = 3500m, ReturnFeeVnd = 0m, AvgTransitDays = 1, CapacityUnits = 35000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "WH-VN-DN", Name = "Kho Trung chuyển & Hoàn Đà Nẵng", Type = "Kho VN", Location = "Liên Chiểu, Đà Nẵng", FreightRatePerKgVnd = 0m, BaseDomesticFeeVnd = 4000m, ReturnFeeVnd = 0m, AvgTransitDays = 2, CapacityUnits = 12000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "LINE-CHINHNGACH", Name = "Line Chính Ngạch Hữu Nghị (C/O Form E)", Type = "ĐVVC TQ-VN", Location = "Bằng Tường ➔ Hữu Nghị ➔ HN/HCM", FreightRatePerKgVnd = 18000m, BaseDomesticFeeVnd = 450000m, ReturnFeeVnd = 0m, AvgTransitDays = 6, CapacityUnits = 100000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "LINE-NHANH-AIR", Name = "Line Ghép Lẻ Nhanh (Test Mẫu 14 Ngày)", Type = "ĐVVC TQ-VN", Location = "Thâm Quyến ➔ Hà Nội / HCM", FreightRatePerKgVnd = 28000m, BaseDomesticFeeVnd = 35000m, ReturnFeeVnd = 0m, AvgTransitDays = 4, CapacityUnits = 15000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "CAR-SPX", Name = "SPX Express (Shopee / Nội địa)", Type = "ĐVVC Nội địa", Location = "Toàn quốc 63 Tỉnh/Thành", FreightRatePerKgVnd = 5000m, BaseDomesticFeeVnd = 18500m, ReturnFeeVnd = 22000m, AvgTransitDays = 2, CapacityUnits = 500000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "CAR-GHN", Name = "Giao Hàng Nhanh (GHN Express)", Type = "ĐVVC Nội địa", Location = "Toàn quốc (Mạnh miền Nam)", FreightRatePerKgVnd = 5500m, BaseDomesticFeeVnd = 21000m, ReturnFeeVnd = 28000m, AvgTransitDays = 2, CapacityUnits = 500000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "CAR-GHTK", Name = "Giao Hàng Tiết Kiệm (GHTK)", Type = "ĐVVC Nội địa", Location = "Toàn quốc (Mạnh tuyến huyện)", FreightRatePerKgVnd = 5200m, BaseDomesticFeeVnd = 20000m, ReturnFeeVnd = 26000m, AvgTransitDays = 3, CapacityUnits = 450000, IsActive = true, UpdatedAtUtc = now },
            new() { Code = "CAR-JT", Name = "J&T Express (TikTok Shop Partner)", Type = "ĐVVC Nội địa", Location = "Toàn quốc & COD VietQR", FreightRatePerKgVnd = 5000m, BaseDomesticFeeVnd = 19500m, ReturnFeeVnd = 25000m, AvgTransitDays = 2, CapacityUnits = 480000, IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.Code)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterWarehouses.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedSalesChannelsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterSalesChannels.AsNoTracking().Select(x => x.ChannelCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterSalesChannel>
        {
            new() { ChannelCode = "CH-TIKTOK", ChannelName = "TikTok Shop Official", Platform = "TikTok Shop", StoreHandle = "@dropshipops.official", CommissionPct = 11.5m, PaymentFeePct = 3.0m, FreeshipXtraPct = 4.5m, VoucherSubsidyPct = 2.0m, SettlementDays = 7, IsActive = true, UpdatedAtUtc = now },
            new() { ChannelCode = "CH-SHOPEE-MALL", ChannelName = "Shopee Mall Flagship", Platform = "Shopee Mall", StoreHandle = "shopee.vn/dropshipopsvn.mall", CommissionPct = 13.5m, PaymentFeePct = 5.0m, FreeshipXtraPct = 5.0m, VoucherSubsidyPct = 2.5m, SettlementDays = 7, IsActive = true, UpdatedAtUtc = now },
            new() { ChannelCode = "CH-SHOPEE-REG", ChannelName = "Shopee Thường (Search)", Platform = "Shopee Thường", StoreHandle = "shopee.vn/smartdesk_vn", CommissionPct = 10.5m, PaymentFeePct = 5.0m, FreeshipXtraPct = 4.0m, VoucherSubsidyPct = 1.5m, SettlementDays = 5, IsActive = true, UpdatedAtUtc = now },
            new() { ChannelCode = "CH-LAZADA", ChannelName = "Lazada LazMall & Choice", Platform = "Lazada", StoreHandle = "lazada.vn/shop/dropshipops", CommissionPct = 11.0m, PaymentFeePct = 3.5m, FreeshipXtraPct = 4.0m, VoucherSubsidyPct = 2.0m, SettlementDays = 7, IsActive = true, UpdatedAtUtc = now },
            new() { ChannelCode = "CH-FACEBOOK", ChannelName = "Facebook Ads & Landing Page", Platform = "Facebook", StoreHandle = "fb.com/SmartDeskVN2026", CommissionPct = 0.0m, PaymentFeePct = 1.0m, FreeshipXtraPct = 0.0m, VoucherSubsidyPct = 3.0m, SettlementDays = 3, IsActive = true, UpdatedAtUtc = now },
            new() { ChannelCode = "CH-ZALO-OA", ChannelName = "Zalo OA & MiniApp Chăm Sóc", Platform = "Zalo OA", StoreHandle = "zalo.me/dropshipopsvn", CommissionPct = 1.5m, PaymentFeePct = 0.5m, FreeshipXtraPct = 0.0m, VoucherSubsidyPct = 2.0m, SettlementDays = 1, IsActive = true, UpdatedAtUtc = now },
            new() { ChannelCode = "CH-WEBSITE", ChannelName = "Website DTC VietQR Direct", Platform = "Website", StoreHandle = "shop.dropshipopsvn.vn", CommissionPct = 0.0m, PaymentFeePct = 0.8m, FreeshipXtraPct = 0.0m, VoucherSubsidyPct = 3.5m, SettlementDays = 1, IsActive = true, UpdatedAtUtc = now },
            new() { ChannelCode = "CH-B2B", ChannelName = "Kênh Quà Tặng Doanh Nghiệp B2B", Platform = "B2B", StoreHandle = "b2b@dropshipopsvn.vn", CommissionPct = 0.0m, PaymentFeePct = 0.0m, FreeshipXtraPct = 0.0m, VoucherSubsidyPct = 5.0m, SettlementDays = 15, IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.ChannelCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterSalesChannels.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedCustomersAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterCustomers.AsNoTracking().Select(x => x.CustomerCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterCustomer>
        {
            new() { CustomerCode = "KH-001", FullName = "Công ty CP Công nghệ Minh Khôi", Phone = "090***118", Province = "TP. Hồ Chí Minh", CustomerType = "B2B", TotalOrders = 14, DeliveredOrders = 14, ReturnedOrders = 0, TotalSpentVnd = 48500000m, CodRiskScore = 5, IsBlacklisted = false, Notes = "Khách B2B đặt quà tặng định kỳ, thanh toán chuyển khoản 100%", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-002", FullName = "Nguyễn Hoàng Nam", Phone = "091***204", Province = "Hà Nội", CustomerType = "VIP", TotalOrders = 9, DeliveredOrders = 9, ReturnedOrders = 0, TotalSpentVnd = 4680000m, CodRiskScore = 8, IsBlacklisted = false, Notes = "VIP Desk Setup, luôn nhận hàng ngay", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-003", FullName = "Trần Thị Thảo Vy", Phone = "098***335", Province = "Đà Nẵng", CustomerType = "VIP", TotalOrders = 7, DeliveredOrders = 7, ReturnedOrders = 0, TotalSpentVnd = 3120000m, CodRiskScore = 10, IsBlacklisted = false, Notes = "Thường thanh toán VietQR giảm 15k", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-004", FullName = "Lê Minh Tuấn", Phone = "093***441", Province = "Cần Thơ", CustomerType = "B2C", TotalOrders = 4, DeliveredOrders = 4, ReturnedOrders = 0, TotalSpentVnd = 1480000m, CodRiskScore = 15, IsBlacklisted = false, Notes = "Đã xác nhận ZNS nhanh", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-005", FullName = "Phạm Ngọc Ánh", Phone = "097***552", Province = "Hải Phòng", CustomerType = "B2C", TotalOrders = 5, DeliveredOrders = 5, ReturnedOrders = 0, TotalSpentVnd = 2190000m, CodRiskScore = 12, IsBlacklisted = false, Notes = "Khách mua đồ gia dụng", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-006", FullName = "Công ty TNHH Kiến Trúc An Gia", Phone = "090***609", Province = "Bình Dương", CustomerType = "B2B", TotalOrders = 11, DeliveredOrders = 11, ReturnedOrders = 0, TotalSpentVnd = 36200000m, CodRiskScore = 5, IsBlacklisted = false, Notes = "Xuất HĐĐT TT78 đầy đủ MST", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-007", FullName = "Vũ Quốc Bảo", Phone = "086***714", Province = "Đồng Nai", CustomerType = "B2C", TotalOrders = 3, DeliveredOrders = 3, ReturnedOrders = 0, TotalSpentVnd = 1250000m, CodRiskScore = 18, IsBlacklisted = false, Notes = "Đặt từ TikTok Shop", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-008", FullName = "Đặng Thanh Hằng", Phone = "094***823", Province = "Khánh Hòa", CustomerType = "VIP", TotalOrders = 8, DeliveredOrders = 8, ReturnedOrders = 0, TotalSpentVnd = 3890000m, CodRiskScore = 9, IsBlacklisted = false, Notes = "Khách thân thiết ngành Chăm sóc cá nhân", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-009", FullName = "Hoàng Gia Huy", Phone = "038***912", Province = "Nghệ An", CustomerType = "B2C", TotalOrders = 3, DeliveredOrders = 2, ReturnedOrders = 1, TotalSpentVnd = 780000m, CodRiskScore = 48, IsBlacklisted = false, Notes = "Từng hoàn 1 đơn do bận công tác", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-010", FullName = "Ngô Phương Linh", Phone = "035***147", Province = "Bắc Ninh", CustomerType = "B2C", TotalOrders = 4, DeliveredOrders = 4, ReturnedOrders = 0, TotalSpentVnd = 1690000m, CodRiskScore = 14, IsBlacklisted = false, Notes = "Mua combo phụ kiện mẹ & bé", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-011", FullName = "Bùi Đức Thắng", Phone = "077***268", Province = "Thanh Hóa", CustomerType = "B2C", TotalOrders = 2, DeliveredOrders = 2, ReturnedOrders = 0, TotalSpentVnd = 898000m, CodRiskScore = 20, IsBlacklisted = false, Notes = "Giao hàng thành công qua SPX", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-012", FullName = "Trịnh Kim Ngân", Phone = "092***379", Province = "Lâm Đồng", CustomerType = "B2C", TotalOrders = 5, DeliveredOrders = 4, ReturnedOrders = 1, TotalSpentVnd = 1520000m, CodRiskScore = 42, IsBlacklisted = false, Notes = "Khuyến khích chuyển khoản trước", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-013", FullName = "Trung tâm Anh ngữ BrightStar", Phone = "090***480", Province = "TP. Hồ Chí Minh", CustomerType = "B2B", TotalOrders = 6, DeliveredOrders = 6, ReturnedOrders = 0, TotalSpentVnd = 22400000m, CodRiskScore = 4, IsBlacklisted = false, Notes = "Đặt bộ quà tặng B2B + STEM", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-014", FullName = "Lý Hải Đăng", Phone = "096***591", Province = "Long An", CustomerType = "B2C", TotalOrders = 3, DeliveredOrders = 3, ReturnedOrders = 0, TotalSpentVnd = 1140000m, CodRiskScore = 16, IsBlacklisted = false, Notes = "Đơn ổn định", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-015", FullName = "Phan Tấn Tài", Phone = "083***602", Province = "Vũng Tàu", CustomerType = "VIP", TotalOrders = 6, DeliveredOrders = 6, ReturnedOrders = 0, TotalSpentVnd = 2940000m, CodRiskScore = 11, IsBlacklisted = false, Notes = "Mua phụ kiện ô tô", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-016", FullName = "Nguyễn Văn Bom (Cảnh báo)", Phone = "090***777", Province = "Cà Mau", CustomerType = "B2C", TotalOrders = 4, DeliveredOrders = 1, ReturnedOrders = 3, TotalSpentVnd = 249000m, CodRiskScore = 95, IsBlacklisted = true, Notes = "BLACKLIST COD: 3 lần không nghe máy bưu tá — Bắt buộc VietQR 100%", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-017", FullName = "Trần Hủy Đơn (Cảnh báo)", Phone = "039***888", Province = "Kiên Giang", CustomerType = "B2C", TotalOrders = 3, DeliveredOrders = 0, ReturnedOrders = 3, TotalSpentVnd = 0m, CodRiskScore = 98, IsBlacklisted = true, Notes = "BLACKLIST COD: Hoàn 3/3 đơn Facebook Ads — Chỉ nhận trả trước VietQR", UpdatedAtUtc = now },
            new() { CustomerCode = "KH-018", FullName = "Lê Tráo Hàng (Cảnh báo)", Phone = "070***999", Province = "Bình Phước", CustomerType = "B2C", TotalOrders = 3, DeliveredOrders = 1, ReturnedOrders = 2, TotalSpentVnd = 199000m, CodRiskScore = 92, IsBlacklisted = true, Notes = "BLACKLIST COD: Nghi vấn tráo hàng hoàn sai tem QR — Chặn xuất COD", UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.CustomerCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterCustomers.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedKocCreatorsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterKocCreators.AsNoTracking().Select(x => x.CreatorCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterKocCreator>
        {
            new() { CreatorCode = "KOC-001", CreatorName = "Minh Setup Lab", ChannelPlatform = "TikTok Shop", Handle = "@minhsetuplab", FollowersCount = 245000, CommissionPct = 15m, PitTaxPct = 7m, BookingFeeVnd = 3500000m, AvgRoas = 5.4m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-002", CreatorName = "Linh Decor Góc Nhỏ", ChannelPlatform = "TikTok Shop", Handle = "@linhdecorgocnho", FollowersCount = 180000, CommissionPct = 15m, PitTaxPct = 7m, BookingFeeVnd = 2500000m, AvgRoas = 4.9m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-003", CreatorName = "Quân Review Công Nghệ", ChannelPlatform = "TikTok Shop", Handle = "@quanreviewtech", FollowersCount = 320000, CommissionPct = 12m, PitTaxPct = 7m, BookingFeeVnd = 4500000m, AvgRoas = 5.1m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-004", CreatorName = "Mèo & Cún House", ChannelPlatform = "TikTok Shop", Handle = "@meocunhouse", FollowersCount = 152000, CommissionPct = 18m, PitTaxPct = 7m, BookingFeeVnd = 1800000m, AvgRoas = 4.6m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-005", CreatorName = "Thảo Vy Mẹ Bỉm", ChannelPlatform = "Shopee Live", Handle = "@thaovymebim", FollowersCount = 128000, CommissionPct = 14m, PitTaxPct = 7m, BookingFeeVnd = 1500000m, AvgRoas = 4.2m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-006", CreatorName = "Huy Auto Tips", ChannelPlatform = "TikTok Shop", Handle = "@huyautotips", FollowersCount = 210000, CommissionPct = 15m, PitTaxPct = 7m, BookingFeeVnd = 3000000m, AvgRoas = 4.8m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-007", CreatorName = "An Nhiên Wellness", ChannelPlatform = "Facebook Reels", Handle = "@annhienwellness", FollowersCount = 96000, CommissionPct = 16m, PitTaxPct = 7m, BookingFeeVnd = 1200000m, AvgRoas = 3.9m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-008", CreatorName = "Khoa DIY Workshop", ChannelPlatform = "YouTube Shorts", Handle = "@khoadiyvn", FollowersCount = 164000, CommissionPct = 14m, PitTaxPct = 7m, BookingFeeVnd = 2200000m, AvgRoas = 4.5m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-009", CreatorName = "Bếp Thông Minh 24h", ChannelPlatform = "Shopee Live", Handle = "@bepthongminh24h", FollowersCount = 195000, CommissionPct = 15m, PitTaxPct = 7m, BookingFeeVnd = 2800000m, AvgRoas = 4.7m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-010", CreatorName = "Nhi Văn Phòng Xinh", ChannelPlatform = "TikTok Shop", Handle = "@nhivanphongxinh", FollowersCount = 112000, CommissionPct = 16m, PitTaxPct = 7m, BookingFeeVnd = 1400000m, AvgRoas = 4.1m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-011", CreatorName = "Tuấn Camping Outdoors", ChannelPlatform = "TikTok Shop", Handle = "@tuancampingvn", FollowersCount = 89000, CommissionPct = 15m, PitTaxPct = 7m, BookingFeeVnd = 1100000m, AvgRoas = 3.8m, Status = "Thử nghiệm", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-012", CreatorName = "Hana Creator Gear", ChannelPlatform = "TikTok Shop", Handle = "@hanacreatorgear", FollowersCount = 275000, CommissionPct = 13m, PitTaxPct = 7m, BookingFeeVnd = 3800000m, AvgRoas = 5.2m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-013", CreatorName = "Cô Giáo STEM Kids", ChannelPlatform = "Facebook Reels", Handle = "@cogiaostemkids", FollowersCount = 104000, CommissionPct = 15m, PitTaxPct = 7m, BookingFeeVnd = 1600000m, AvgRoas = 4.0m, Status = "Đang hợp tác", UpdatedAtUtc = now },
            new() { CreatorCode = "KOC-014", CreatorName = "Đạt Săn Deal Live", ChannelPlatform = "Lazada Live", Handle = "@datsandeallive", FollowersCount = 78000, CommissionPct = 12m, PitTaxPct = 7m, BookingFeeVnd = 900000m, AvgRoas = 2.9m, Status = "Tạm dừng", UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.CreatorCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterKocCreators.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedPriceCombosAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterPriceCombos.AsNoTracking().Select(x => x.PriceCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterPriceCombo>
        {
            new() { PriceCode = "CMB-B2B-PENBOOK", ComboName = "Combo B2B Sổ Da + Hộp 12 Bút Gel (Thoát bẫy giá rẻ)", TargetChannel = "B2B", SkuComposition = "1x Sổ da A5 + 12x OFF-TRAP-PEN", BaseCostVnd = 58000m, SalePriceVnd = 149000m, GrossMarginPct = 61.1m, PromoType = "Combo thoát bẫy đỏ", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-DESK-PRO", ComboName = "Combo Desk Setup: Đèn Màn Hình + Giá Đỡ Nhôm", TargetChannel = "TikTok Shop", SkuComposition = "1x OFF-LIGHTBAR-PRO + 1x TECH-STAND-ALU", BaseCostVnd = 266000m, SalePriceVnd = 739000m, GrossMarginPct = 64.0m, PromoType = "Combo tăng AOV", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-CHARGE-DUO", ComboName = "Combo Sạc Toàn Năng: Đế Qi2 3-in-1 + Củ GaN 65W", TargetChannel = "Shopee Mall", SkuComposition = "1x TECH-QI2-3IN1 + 1x TECH-GAN-65W", BaseCostVnd = 317000m, SalePriceVnd = 859000m, GrossMarginPct = 63.1m, PromoType = "Combo tăng AOV", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-PET-CARE", ComboName = "Combo Spa Thú Cưng: Lược Hơi Nước + Tinh Dầu Khử Mùi", TargetChannel = "TikTok Shop", SkuComposition = "2x PET-STEAM-BRUSH", BaseCostVnd = 96000m, SalePriceVnd = 319000m, GrossMarginPct = 69.9m, PromoType = "Mua 2 giảm 10%", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-AUTO-CLEAN", ComboName = "Combo Xe Sạch & An Toàn: Hút Bụi 16000Pa + HUD GPS", TargetChannel = "Facebook", SkuComposition = "1x AUTO-VAC-BLOW + 1x AUTO-HUD-GPS", BaseCostVnd = 287000m, SalePriceVnd = 769000m, GrossMarginPct = 62.7m, PromoType = "Combo tăng AOV", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-CREATOR-KIT", ComboName = "Combo Creator Live: Mic 2TX-1RX + Đèn Hoàng Hôn", TargetChannel = "TikTok Shop", SkuComposition = "1x LIVE-MIC-2RX + 1x DECOR-SUNSET-RGB", BaseCostVnd = 213000m, SalePriceVnd = 599000m, GrossMarginPct = 64.4m, PromoType = "Gói KOC", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-HOME-SMART", ComboName = "Combo Nhà Gọn Sạch: Hàn Túi Hút Chân Không + Nhả Xà Phòng", TargetChannel = "Shopee Thường", SkuComposition = "1x HOME-SEALER-PRO + 1x HOME-DISPENSER", BaseCostVnd = 172000m, SalePriceVnd = 489000m, GrossMarginPct = 64.8m, PromoType = "Combo tăng AOV", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-OFFICE-WELL", ComboName = "Combo Dân Văn Phòng: Đèn Màn Hình + Massage Cổ EMS", TargetChannel = "Zalo OA", SkuComposition = "1x OFF-LIGHTBAR-PRO + 1x CARE-EMS-NECK", BaseCostVnd = 276000m, SalePriceVnd = 789000m, GrossMarginPct = 65.0m, PromoType = "VietQR -30k", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-B2B-CORP30", ComboName = "Gói Quà Tặng Hội Nghị 30 Bộ Sổ Bút Khắc Logo", TargetChannel = "B2B", SkuComposition = "30x OFF-B2B-GIFTSET", BaseCostVnd = 2880000m, SalePriceVnd = 8900000m, GrossMarginPct = 67.6m, PromoType = "Chiết khấu sỉ B2B", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-CAMP-NIGHT", ComboName = "Combo Dã Ngoại: Quạt Đèn Lều 10000mAh + Dây Kháng Lực", TargetChannel = "Lazada", SkuComposition = "1x CAMP-FAN-LED + 1x SPORT-BAND-PRO", BaseCostVnd = 184000m, SalePriceVnd = 519000m, GrossMarginPct = 64.5m, PromoType = "Flash Sale", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-DIY-TECH", ComboName = "Combo Thợ Kỹ Thuật: Tua Vít Điện 48 Đầu + Củ Sạc GaN 65W", TargetChannel = "Shopee Mall", SkuComposition = "1x DIY-SCREW-48 + 1x TECH-GAN-65W", BaseCostVnd = 267000m, SalePriceVnd = 699000m, GrossMarginPct = 61.8m, PromoType = "Combo tăng AOV", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now },
            new() { PriceCode = "CMB-VIETQR-VIP", ComboName = "Ưu đãi Trả trước VietQR -15k (Chống Bom COD)", TargetChannel = "Website", SkuComposition = "Áp dụng toàn bộ đơn >= 250k", BaseCostVnd = 15000m, SalePriceVnd = 250000m, GrossMarginPct = 94.0m, PromoType = "VietQR Prepaid", ValidFrom = "2026-01-01", ValidTo = "2026-12-31", IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.PriceCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterPriceCombos.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedTaxFxRulesAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterTaxFxRules.AsNoTracking().Select(x => x.RuleCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterTaxFxRule>
        {
            new() { RuleCode = "TAX-2026-MICRO", RuleName = "Cá nhân / HKD <= 1 tỷ/năm (Miễn thuế GTGT & TNCN NĐ 141)", RegimeType = "INDIVIDUAL_EXEMPT_1B", CnyVndRate = 3550m, VatPct = 0m, PitOrCitPct = 0m, DefaultAdsPct = 12m, PackagingCostVnd = 3000m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-HKD-REV", RuleName = "HKD 1–3 tỷ/năm (Khoán doanh thu 1% GTGT + 0.5% TNCN)", RegimeType = "HKD_1B_3B_REVENUE", CnyVndRate = 3550m, VatPct = 1.0m, PitOrCitPct = 0.5m, DefaultAdsPct = 14m, PackagingCostVnd = 3200m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-HKD-1B3B", RuleName = "HKD 1–3 tỷ/năm (Tính trên Lợi nhuận 15% TNCN)", RegimeType = "HKD_1B_3B_PROFIT", CnyVndRate = 3550m, VatPct = 1.0m, PitOrCitPct = 15.0m, DefaultAdsPct = 14m, PackagingCostVnd = 3500m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-HKD-3B50B", RuleName = "HKD 3–50 tỷ/năm (Hóa đơn MTT + 17% trên Lợi nhuận)", RegimeType = "HKD_3B_50B_PROFIT", CnyVndRate = 3550m, VatPct = 1.0m, PitOrCitPct = 17.0m, DefaultAdsPct = 15m, PackagingCostVnd = 3500m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-CORP-15", RuleName = "Doanh nghiệp Siêu nhỏ < 3 tỷ (Thuế TNDN 15% + VAT 8%)", RegimeType = "CORP_MICRO_15", CnyVndRate = 3550m, VatPct = 8.0m, PitOrCitPct = 15.0m, DefaultAdsPct = 15m, PackagingCostVnd = 3500m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-CORP-17", RuleName = "Doanh nghiệp Nhỏ 3–50 tỷ (Thuế TNDN 17% + VAT 8% - Chuẩn)", RegimeType = "CORP_SMALL_17", CnyVndRate = 3550m, VatPct = 8.0m, PitOrCitPct = 17.0m, DefaultAdsPct = 15m, PackagingCostVnd = 3500m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-CORP-20", RuleName = "Doanh nghiệp Phổ thông > 50 tỷ (Thuế TNDN 20% + VAT 10%)", RegimeType = "CORP_STANDARD_20", CnyVndRate = 3550m, VatPct = 10.0m, PitOrCitPct = 20.0m, DefaultAdsPct = 16m, PackagingCostVnd = 4000m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-KOC-AFF", RuleName = "Khấu trừ Hoa hồng Affiliate Cá nhân (NĐ 117/2025: 5% VAT + 2% TNCN)", RegimeType = "KOC_AFFILIATE_7PCT", CnyVndRate = 3550m, VatPct = 5.0m, PitOrCitPct = 2.0m, DefaultAdsPct = 0m, PackagingCostVnd = 0m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "TAX-2026-KOC-BOOK", RuleName = "Khấu trừ Booking KOC >= 2 triệu/lần (TT 111/2013: 10% TNCN)", RegimeType = "KOC_BOOKING_10PCT", CnyVndRate = 3550m, VatPct = 0m, PitOrCitPct = 10.0m, DefaultAdsPct = 0m, PackagingCostVnd = 0m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now },
            new() { RuleCode = "FX-2026-FCT-ADS", RuleName = "Thuế Nhà thầu Ads Nước ngoài (TikTok/Meta: 5% VAT + 5% TNDN) & Tỷ giá Buffer", RegimeType = "FCT_FOREIGN_ADS", CnyVndRate = 3600m, VatPct = 5.0m, PitOrCitPct = 5.0m, DefaultAdsPct = 15m, PackagingCostVnd = 3500m, EffectiveYear = 2026, IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.RuleCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterTaxFxRules.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedReturnSlaTemplatesAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = new HashSet<string>(
            await db.MasterReturnSlaTemplates.AsNoTracking().Select(x => x.TemplateCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<MasterReturnSlaTemplate>
        {
            new() { TemplateCode = "RET-BOMB-01", Category = "Lý do hoàn", Title = "Khách không nghe máy / Bom hàng COD nhiều lần", SlaHours = 24, TriggerEvent = "Hoàn COD lần >= 2", ContentPreview = "Tự động cộng +30 điểm rủi ro vào MasterCustomers; bật cảnh báo VietQR cho đơn kế tiếp.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "RET-DEFECT-02", Category = "Lý do hoàn", Title = "Sản phẩm lỗi kỹ thuật / Vỡ khi vận chuyển", SlaHours = 12, TriggerEvent = "Ticket Đổi mới 7 ngày", ContentPreview = "Nhập kho phân loại hàng lỗi; kích hoạt claim bồi hoàn xưởng 1688 nếu tỷ lệ lỗi > 2%.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "RET-QR-03", Category = "Lý do hoàn", Title = "Nghi vấn tráo hàng hoàn (Sai mã Tem QR)", SlaHours = 6, TriggerEvent = "Quét QR trả hàng không khớp", ContentPreview = "Chụp ảnh đối chiếu QR xuất kho + Video mở hộp; mở khiếu nại sàn TMĐT trong 24h.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "SLA-ZNS-01", Category = "SLA", Title = "SLA Xác nhận đơn rủi ro cao qua ZNS", SlaHours = 2, TriggerEvent = "Đơn có CodRiskScore > 60", ContentPreview = "Tạm giữ xuất kho tối đa 2 giờ để khách xác nhận ZNS hoặc chuyển VietQR giảm 15.000đ.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "SLA-PACK-02", Category = "SLA", Title = "SLA Đóng gói & Bàn giao ĐVVC trước Cut-off 16:00", SlaHours = 4, TriggerEvent = "Đơn xác nhận hợp lệ", ContentPreview = "Đóng gói, dán Nhãn phụ NĐ 43 + Tem QR và bàn giao SPX/GHN/J&T trong ngày.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "SLA-CSKH-03", Category = "SLA", Title = "SLA Phản hồi Ticket Bảo hành & Đổi trả 7 ngày", SlaHours = 24, TriggerEvent = "Phát sinh Ticket CSKH mới", ContentPreview = "CSKH phản hồi hướng dẫn kiểm tra hoặc cấp mã đổi mới trong vòng 24 giờ.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "ZNS-VIETQR-01", Category = "Mẫu ZNS", Title = "ZNS Mời chuyển khoản VietQR giảm ngay 15.000đ", SlaHours = 2, TriggerEvent = "RiskScore > 60", ContentPreview = "Chào {{CustomerName}}, đơn {{OrderCode}} giá {{TotalVnd}}. Chuyển VietQR ngay để được giảm 15.000đ và ưu tiên giao hỏa tốc!", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "ZNS-SHIP-02", Category = "Mẫu ZNS", Title = "ZNS Thông báo đã bàn giao ĐVVC & Hướng dẫn HDSD", SlaHours = 1, TriggerEvent = "Chuyển trạng thái Đang giao", ContentPreview = "Đơn {{OrderCode}} đã giao cho {{CarrierName}} (mã {{TrackingCode}}). Quét QR trên hộp để xem video HDSD & kích hoạt BH 12T.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "ZNS-DELIVERED-03", Category = "Mẫu ZNS", Title = "ZNS Kích hoạt Bảo hành Điện tử & Xin đánh giá 5★", SlaHours = 24, TriggerEvent = "Giao thành công", ContentPreview = "Cảm ơn {{CustomerName}} đã nhận {{ProductName}}. Tem QR bảo hành 12 tháng đã được kích hoạt tự động!", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "MAIL-B2B-01", Category = "Mẫu Email", Title = "Email Báo giá Combo B2B & Hóa đơn Điện tử TT78", SlaHours = 4, TriggerEvent = "Đơn B2B xác nhận", ContentPreview = "Kính gửi {{CompanyName}}, đính kèm báo giá gói quà tặng B2B và bản XML/PDF Hóa đơn điện tử TT78 2.1.0.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "MAIL-CLAIM-02", Category = "Mẫu Email", Title = "Email / Tin nhắn Khiếu nại Tỷ lệ lỗi với Xưởng 1688", SlaHours = 48, TriggerEvent = "DefectRate > 2%", ContentPreview = "Gửi {{SupplierName}}: Lô {{BatchCode}} phát sinh {{DamagedQty}} sản phẩm lỗi. Đề nghị bù hàng vào PO kế tiếp.", IsActive = true, UpdatedAtUtc = now },
            new() { TemplateCode = "MAIL-TAX-03", Category = "Mẫu Email", Title = "Email Tổng hợp Bảng kê Khấu trừ Thuế KOC 7% / 10%", SlaHours = 72, TriggerEvent = "Chốt đối soát KOC tháng", ContentPreview = "Gửi {{KocName}}: Tổng hợp hoa hồng, thuế khấu trừ 7% NĐ 117/2025 & 10% TNCN TT 111/2013 đã kê khai.", IsActive = true, UpdatedAtUtc = now }
        };

        var toAdd = items.Where(x => !existing.Contains(x.TemplateCode)).ToList();
        if (toAdd.Count > 0)
        {
            db.MasterReturnSlaTemplates.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }
}
