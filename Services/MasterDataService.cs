using System.Globalization;
using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

public sealed class MasterColumnDef
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Type { get; init; } = "text"; // text | money | pct | number | bool | badge
    public double Width { get; init; } = 18;
    public bool Required { get; init; }
    public bool ReadOnlyOnEdit { get; init; }
    public string? OptionsCsv { get; init; }
    public bool HideInTable { get; init; }
}

public sealed class MasterCatalogItemDto
{
    public string Key { get; set; } = string.Empty;
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ShortTitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CodeField { get; set; } = string.Empty;
    public int Count { get; set; }
    public List<MasterColumnDef> Columns { get; set; } = new();
}

public sealed class MasterPagedResult
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ShortTitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CodeField { get; set; } = string.Empty;
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalItems { get; set; }
    public int TotalPages { get; set; }
    public List<MasterColumnDef> Columns { get; set; } = new();
    public List<object> Items { get; set; } = new();
}

public sealed class MasterExportDataset
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public List<MasterColumnDef> Columns { get; init; } = new();
    public List<Dictionary<string, object?>> Rows { get; init; } = new();
}

public sealed class MasterCrudException : Exception
{
    public int StatusCode { get; }
    public MasterCrudException(int statusCode, string message) : base(message) => StatusCode = statusCode;
}

/// <summary>
/// Quản lý thống nhất 10 danh mục Master Data (Schema, Catalog, Search, Pagination, CRUD, Export Projection).
/// </summary>
public sealed class MasterDataService
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private readonly IUrlSafetyValidator _urlValidator;

    public MasterDataService(IUrlSafetyValidator urlValidator)
    {
        _urlValidator = urlValidator;
    }

    private sealed class MasterDescriptor
    {
        public string Key { get; init; } = string.Empty;
        public int Order { get; init; }
        public string Title { get; init; } = string.Empty;
        public string ShortTitle { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string CodeField { get; init; } = string.Empty;
        public List<MasterColumnDef> Columns { get; init; } = new();
        public Func<AppDbContext, CancellationToken, Task<int>> CountAsync { get; init; } = default!;
        public Func<AppDbContext, string?, CancellationToken, Task<List<object>>> FetchFilteredAsync { get; init; } = default!;
        public Func<AppDbContext, JsonElement, CancellationToken, Task<object>> CreateAsync { get; init; } = default!;
        public Func<AppDbContext, int, JsonElement, CancellationToken, Task<object>> UpdateAsync { get; init; } = default!;
        public Func<AppDbContext, int, CancellationToken, Task<bool>> DeleteAsync { get; init; } = default!;
    }

    private readonly IReadOnlyList<MasterDescriptor> _descriptors = BuildDescriptors();

    public string? ResolveCanonicalKey(string? rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey)) return null;
        var norm = rawKey.Trim().ToLowerInvariant();
        return norm switch
        {
            "products" or "master-products" or "masterproducts" or "skus" => "products",
            "categories" or "master-categories" or "mastercategories" => "categories",
            "suppliers" or "master-suppliers" or "mastersuppliers" => "suppliers",
            "warehouses" or "master-warehouses" or "masterwarehouses" or "shipping-lines" => "warehouses",
            "channels" or "sales-channels" or "master-sales-channels" or "mastersaleschannels" or "stores" => "channels",
            "customers" or "master-customers" or "mastercustomers" => "customers",
            "koc-creators" or "creators" or "koc" or "master-koc-creators" or "masterkoccreators" => "koc-creators",
            "price-combos" or "combos" or "price-lists" or "master-price-combos" or "masterpricecombos" => "price-combos",
            "tax-fx-rules" or "tax-rules" or "master-tax-fx-rules" or "mastertaxfxrules" => "tax-fx-rules",
            "return-sla-templates" or "ops-rules" or "templates" or "master-return-sla-templates" or "masterreturnslatemplates" => "return-sla-templates",
            _ => null
        };
    }

    public async Task<List<MasterCatalogItemDto>> GetCatalogAsync(AppDbContext db, CancellationToken ct = default)
    {
        var result = new List<MasterCatalogItemDto>(_descriptors.Count);
        foreach (var d in _descriptors)
        {
            var count = await d.CountAsync(db, ct);
            result.Add(new MasterCatalogItemDto
            {
                Key = d.Key,
                Order = d.Order,
                Title = d.Title,
                ShortTitle = d.ShortTitle,
                Description = d.Description,
                CodeField = d.CodeField,
                Count = count,
                Columns = d.Columns
            });
        }
        return result;
    }

    public async Task<MasterPagedResult?> GetPagedAsync(
        AppDbContext db,
        string rawKey,
        string? q,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var d = GetDescriptor(rawKey);
        if (d == null) return null;

        var safePageSize = Math.Clamp(pageSize <= 0 ? 15 : pageSize, 1, 100);
        var all = await d.FetchFilteredAsync(db, q, ct);
        var totalItems = all.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)safePageSize));
        var safePage = Math.Clamp(page <= 0 ? 1 : page, 1, totalPages);
        var pagedItems = all.Skip((safePage - 1) * safePageSize).Take(safePageSize).ToList();

        return new MasterPagedResult
        {
            Key = d.Key,
            Title = d.Title,
            ShortTitle = d.ShortTitle,
            Description = d.Description,
            CodeField = d.CodeField,
            Page = safePage,
            PageSize = safePageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Columns = d.Columns,
            Items = pagedItems
        };
    }

    public async Task<MasterExportDataset?> GetExportDatasetAsync(
        AppDbContext db,
        string rawKey,
        string? q,
        CancellationToken ct = default)
    {
        var d = GetDescriptor(rawKey);
        if (d == null) return null;

        var all = await d.FetchFilteredAsync(db, q, ct);
        var rows = new List<Dictionary<string, object?>>(all.Count);
        foreach (var item in all)
        {
            var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            var json = JsonSerializer.SerializeToElement(item, WebJson);
            foreach (var col in d.Columns)
            {
                dict[col.Key] = json.TryGetProperty(col.Key, out var prop)
                    ? ExtractJsonValue(prop)
                    : null;
            }
            rows.Add(dict);
        }

        return new MasterExportDataset
        {
            Key = d.Key,
            Title = d.Title,
            Description = d.Description,
            Columns = d.Columns,
            Rows = rows
        };
    }

    public async Task<object> CreateAsync(AppDbContext db, string rawKey, JsonElement body, CancellationToken ct = default)
    {
        var d = GetDescriptor(rawKey) ?? throw new MasterCrudException(404, $"Không tìm thấy danh mục Master '{rawKey}'.");
        await ValidateUrlsInJsonAsync(body, ct);
        return await d.CreateAsync(db, body, ct);
    }

    public async Task<object> UpdateAsync(AppDbContext db, string rawKey, int id, JsonElement body, CancellationToken ct = default)
    {
        var d = GetDescriptor(rawKey) ?? throw new MasterCrudException(404, $"Không tìm thấy danh mục Master '{rawKey}'.");
        await ValidateUrlsInJsonAsync(body, ct);
        return await d.UpdateAsync(db, id, body, ct);
    }

    public async Task<bool> DeleteAsync(AppDbContext db, string rawKey, int id, CancellationToken ct = default)
    {
        var d = GetDescriptor(rawKey) ?? throw new MasterCrudException(404, $"Không tìm thấy danh mục Master '{rawKey}'.");
        return await d.DeleteAsync(db, id, ct);
    }

    private MasterDescriptor? GetDescriptor(string rawKey)
    {
        var canonical = ResolveCanonicalKey(rawKey);
        return canonical == null ? null : _descriptors.FirstOrDefault(x => x.Key == canonical);
    }

    private async Task ValidateUrlsInJsonAsync(JsonElement body, CancellationToken ct)
    {
        if (body.ValueKind != JsonValueKind.Object)
        {
            throw new MasterCrudException(400, "Payload JSON không hợp lệ.");
        }

        foreach (var field in new[] { "imageUrl", "ImageUrl" })
        {
            if (body.TryGetProperty(field, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                var url = prop.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(url))
                {
                    if (url.Contains("minisso-pw2f.onrender.com", StringComparison.OrdinalIgnoreCase) ||
                        url.Contains("/portal", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new MasterCrudException(400, "Liên kết nội bộ không được phép lưu trong cổng Public.");
                    }
                    var (isValid, err) = await _urlValidator.ValidatePublicHttpUrlAsync(url, ct);
                    if (!isValid)
                    {
                        throw new MasterCrudException(400, err ?? "URL không hợp lệ.");
                    }
                }
            }
        }
    }

    private static object? ExtractJsonValue(JsonElement prop) => prop.ValueKind switch
    {
        JsonValueKind.String => prop.GetString(),
        JsonValueKind.Number => prop.TryGetInt64(out var l) ? l : prop.GetDecimal(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    private static string GetStr(JsonElement el, string camelKey, string fallback = "")
    {
        if (TryGetProp(el, camelKey, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.String) return (prop.GetString() ?? string.Empty).Trim();
            if (prop.ValueKind == JsonValueKind.Number || prop.ValueKind == JsonValueKind.True || prop.ValueKind == JsonValueKind.False)
                return prop.ToString().Trim();
        }
        return fallback;
    }

    private static decimal GetDec(JsonElement el, string camelKey, decimal fallback = 0m)
    {
        if (TryGetProp(el, camelKey, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var d)) return d;
            if (prop.ValueKind == JsonValueKind.String &&
                decimal.TryParse(prop.GetString()?.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                return parsed;
        }
        return fallback;
    }

    private static int GetInt(JsonElement el, string camelKey, int fallback = 0)
    {
        if (TryGetProp(el, camelKey, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var i)) return i;
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var d)) return (int)Math.Round(d);
            if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString()?.Trim(), out var parsed)) return parsed;
        }
        return fallback;
    }

    private static bool GetBool(JsonElement el, string camelKey, bool fallback = true)
    {
        if (TryGetProp(el, camelKey, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.True) return true;
            if (prop.ValueKind == JsonValueKind.False) return false;
            if (prop.ValueKind == JsonValueKind.String && bool.TryParse(prop.GetString()?.Trim(), out var b)) return b;
        }
        return fallback;
    }

    private static bool TryGetProp(JsonElement el, string camelKey, out JsonElement value)
    {
        if (el.TryGetProperty(camelKey, out value)) return true;
        var pascal = char.ToUpperInvariant(camelKey[0]) + camelKey[1..];
        if (el.TryGetProperty(pascal, out value)) return true;
        foreach (var p in el.EnumerateObject())
        {
            if (string.Equals(p.Name, camelKey, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string RequireNonEmpty(string value, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new MasterCrudException(400, $"Trường '{label}' không được để trống.");
        return value.Trim();
    }

    private static bool ContainsTerm(string? text, string term)
        => !string.IsNullOrWhiteSpace(text) && text.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static List<MasterDescriptor> BuildDescriptors() => new()
    {
        new MasterDescriptor
        {
            Key = "products",
            Order = 1,
            Title = "01. Danh mục Vật phẩm / SKU & Biến thể",
            ShortTitle = "Vật phẩm / SKU",
            Description = "Quản lý chuẩn hóa SKU, biến thể màu/phiên bản, trọng lượng, HS Code, giá vốn 3 cấp và nhãn phụ NĐ 43.",
            CodeField = "skuCode",
            Columns = new()
            {
                new() { Key = "imageUrl", Label = "Ảnh SKU", Type = "image", Width = 10 },
                new() { Key = "skuCode", Label = "Mã SKU", Type = "badge", Width = 20, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "productName", Label = "Tên sản phẩm", Type = "text", Width = 36, Required = true },
                new() { Key = "variantName", Label = "Biến thể", Type = "text", Width = 22 },
                new() { Key = "categoryCode", Label = "Mã ngành", Type = "badge", Width = 14, Required = true },
                new() { Key = "supplierCode", Label = "Mã NCC", Type = "text", Width = 14 },
                new() { Key = "barcode", Label = "Barcode", Type = "text", Width = 16, HideInTable = true },
                new() { Key = "weightKg", Label = "Nặng (kg)", Type = "number", Width = 11 },
                new() { Key = "dimensionsCm", Label = "Kích thước", Type = "text", Width = 14, HideInTable = true },
                new() { Key = "hsCode", Label = "HS Code", Type = "text", Width = 14 },
                new() { Key = "baseCostVnd", Label = "Giá vốn lẻ", Type = "money", Width = 15 },
                new() { Key = "wholesaleCostVnd", Label = "Giá vốn lô", Type = "money", Width = 15 },
                new() { Key = "retailPriceVnd", Label = "Giá bán mục tiêu", Type = "money", Width = 16 },
                new() { Key = "minMarginPct", Label = "Biên min %", Type = "pct", Width = 12 },
                new() { Key = "subLabelStatus", Label = "Nhãn NĐ 43", Type = "badge", Width = 20 },
                new() { Key = "isActive", Label = "Trạng thái", Type = "bool", Width = 12 }
            },
            CountAsync = (db, ct) => db.MasterProducts.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterProducts.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.SkuCode, term) || ContainsTerm(x.ProductName, term) ||
                        ContainsTerm(x.VariantName, term) || ContainsTerm(x.CategoryCode, term) ||
                        ContainsTerm(x.SupplierCode, term) || ContainsTerm(x.HsCode, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "skuCode"), "Mã SKU").ToUpperInvariant();
                if (await db.MasterProducts.AnyAsync(x => x.SkuCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã SKU '{code}' đã tồn tại.");

                var entity = new MasterProduct
                {
                    SkuCode = code,
                    ProductName = RequireNonEmpty(GetStr(body, "productName"), "Tên sản phẩm"),
                    VariantName = GetStr(body, "variantName", "Tiêu chuẩn"),
                    CategoryCode = RequireNonEmpty(GetStr(body, "categoryCode", "CAT-OFF"), "Mã ngành"),
                    SupplierCode = GetStr(body, "supplierCode", "SUP-SZ-OPT"),
                    Barcode = GetStr(body, "barcode"),
                    WeightKg = Math.Max(0.01m, GetDec(body, "weightKg", 0.35m)),
                    DimensionsCm = GetStr(body, "dimensionsCm", "20x15x8"),
                    HsCode = GetStr(body, "hsCode", "9405.42.90"),
                    BaseCostVnd = Math.Max(0m, GetDec(body, "baseCostVnd")),
                    WholesaleCostVnd = Math.Max(0m, GetDec(body, "wholesaleCostVnd")),
                    RetailPriceVnd = Math.Max(0m, GetDec(body, "retailPriceVnd")),
                    MinMarginPct = GetDec(body, "minMarginPct", 15m),
                    SubLabelStatus = GetStr(body, "subLabelStatus", "Đạt chuẩn NĐ 43"),
                    ImageUrl = GetStr(body, "imageUrl"),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterProducts.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterProducts.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy SKU #{id}.");
                entity.ProductName = RequireNonEmpty(GetStr(body, "productName", entity.ProductName), "Tên sản phẩm");
                entity.VariantName = GetStr(body, "variantName", entity.VariantName);
                entity.CategoryCode = RequireNonEmpty(GetStr(body, "categoryCode", entity.CategoryCode), "Mã ngành");
                entity.SupplierCode = GetStr(body, "supplierCode", entity.SupplierCode);
                entity.Barcode = GetStr(body, "barcode", entity.Barcode);
                entity.WeightKg = Math.Max(0.01m, GetDec(body, "weightKg", entity.WeightKg));
                entity.DimensionsCm = GetStr(body, "dimensionsCm", entity.DimensionsCm);
                entity.HsCode = GetStr(body, "hsCode", entity.HsCode);
                entity.BaseCostVnd = Math.Max(0m, GetDec(body, "baseCostVnd", entity.BaseCostVnd));
                entity.WholesaleCostVnd = Math.Max(0m, GetDec(body, "wholesaleCostVnd", entity.WholesaleCostVnd));
                entity.RetailPriceVnd = Math.Max(0m, GetDec(body, "retailPriceVnd", entity.RetailPriceVnd));
                entity.MinMarginPct = GetDec(body, "minMarginPct", entity.MinMarginPct);
                entity.SubLabelStatus = GetStr(body, "subLabelStatus", entity.SubLabelStatus);
                entity.ImageUrl = GetStr(body, "imageUrl", entity.ImageUrl);
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterProducts.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterProducts.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "categories",
            Order = 2,
            Title = "02. Ngành hàng & Định mức Phí / Thuế 2026",
            ShortTitle = "Ngành hàng & Phí",
            Description = "Biểu phí cố định TikTok Shop, Shopee, Lazada, VAT 8%/10%, tỷ lệ hoàn COD chuẩn và biên an toàn từng ngành.",
            CodeField = "categoryCode",
            Columns = new()
            {
                new() { Key = "categoryCode", Label = "Mã ngành", Type = "badge", Width = 14, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "categoryName", Label = "Tên ngành hàng", Type = "text", Width = 32, Required = true },
                new() { Key = "tikTokFeePct", Label = "Phí TikTok %", Type = "pct", Width = 14 },
                new() { Key = "shopeeFeePct", Label = "Phí Shopee %", Type = "pct", Width = 14 },
                new() { Key = "lazadaFeePct", Label = "Phí Lazada %", Type = "pct", Width = 14 },
                new() { Key = "vatRatePct", Label = "VAT %", Type = "pct", Width = 11 },
                new() { Key = "defaultCodReturnPct", Label = "Hoàn COD %", Type = "pct", Width = 13 },
                new() { Key = "minSafeMarginPct", Label = "Biên an toàn %", Type = "pct", Width = 15 },
                new() { Key = "isActive", Label = "Kích hoạt", Type = "bool", Width = 12 }
            },
            CountAsync = (db, ct) => db.MasterCategories.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterCategories.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x => ContainsTerm(x.CategoryCode, term) || ContainsTerm(x.CategoryName, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "categoryCode"), "Mã ngành").ToUpperInvariant();
                if (await db.MasterCategories.AnyAsync(x => x.CategoryCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã ngành '{code}' đã tồn tại.");
                var entity = new MasterCategory
                {
                    CategoryCode = code,
                    CategoryName = RequireNonEmpty(GetStr(body, "categoryName"), "Tên ngành hàng"),
                    TikTokFeePct = GetDec(body, "tikTokFeePct", 11.5m),
                    ShopeeFeePct = GetDec(body, "shopeeFeePct", 13.5m),
                    LazadaFeePct = GetDec(body, "lazadaFeePct", 12.0m),
                    VatRatePct = GetDec(body, "vatRatePct", 8m),
                    DefaultCodReturnPct = GetDec(body, "defaultCodReturnPct", 12m),
                    MinSafeMarginPct = GetDec(body, "minSafeMarginPct", 15m),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterCategories.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterCategories.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy ngành hàng #{id}.");
                entity.CategoryName = RequireNonEmpty(GetStr(body, "categoryName", entity.CategoryName), "Tên ngành hàng");
                entity.TikTokFeePct = GetDec(body, "tikTokFeePct", entity.TikTokFeePct);
                entity.ShopeeFeePct = GetDec(body, "shopeeFeePct", entity.ShopeeFeePct);
                entity.LazadaFeePct = GetDec(body, "lazadaFeePct", entity.LazadaFeePct);
                entity.VatRatePct = GetDec(body, "vatRatePct", entity.VatRatePct);
                entity.DefaultCodReturnPct = GetDec(body, "defaultCodReturnPct", entity.DefaultCodReturnPct);
                entity.MinSafeMarginPct = GetDec(body, "minSafeMarginPct", entity.MinSafeMarginPct);
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterCategories.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterCategories.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "suppliers",
            Order = 3,
            Title = "03. Xưởng nguồn & Nhà cung cấp (1688 / Taobao / VN)",
            ShortTitle = "Nhà cung cấp",
            Description = "Hồ sơ xưởng 1688 Đầu Trâu, shop Taobao test trend và Tổng kho VN kèm uy tín, MOQ, lead time và tỷ lệ lỗi.",
            CodeField = "supplierCode",
            Columns = new()
            {
                new() { Key = "supplierCode", Label = "Mã NCC", Type = "badge", Width = 15, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "supplierName", Label = "Tên xưởng / NCC", Type = "text", Width = 34, Required = true },
                new() { Key = "platform", Label = "Nền tảng", Type = "badge", Width = 14, Required = true, OptionsCsv = "1688,Taobao,Tổng kho VN" },
                new() { Key = "clusterRegion", Label = "Cụm sản xuất", Type = "text", Width = 24 },
                new() { Key = "badge", Label = "Huy hiệu", Type = "badge", Width = 18 },
                new() { Key = "rating", Label = "Uy tín ★", Type = "number", Width = 10 },
                new() { Key = "yearsActive", Label = "Năm HĐ", Type = "number", Width = 10 },
                new() { Key = "repeatBuyerPct", Label = "Quay lại %", Type = "pct", Width = 12 },
                new() { Key = "moqUnits", Label = "MOQ", Type = "number", Width = 9 },
                new() { Key = "leadTimeDays", Label = "Lead (ngày)", Type = "number", Width = 12 },
                new() { Key = "defectRatePct", Label = "Lỗi NSX %", Type = "pct", Width = 11 },
                new() { Key = "contactChannel", Label = "Liên hệ", Type = "text", Width = 24 },
                new() { Key = "isActive", Label = "Hoạt động", Type = "bool", Width = 11 }
            },
            CountAsync = (db, ct) => db.MasterSuppliers.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterSuppliers.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.SupplierCode, term) || ContainsTerm(x.SupplierName, term) ||
                        ContainsTerm(x.Platform, term) || ContainsTerm(x.ClusterRegion, term) ||
                        ContainsTerm(x.Badge, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "supplierCode"), "Mã NCC").ToUpperInvariant();
                if (await db.MasterSuppliers.AnyAsync(x => x.SupplierCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã NCC '{code}' đã tồn tại.");
                var entity = new MasterSupplier
                {
                    SupplierCode = code,
                    SupplierName = RequireNonEmpty(GetStr(body, "supplierName"), "Tên xưởng / NCC"),
                    Platform = GetStr(body, "platform", "1688"),
                    ClusterRegion = GetStr(body, "clusterRegion", "Thâm Quyến"),
                    Badge = GetStr(body, "badge", "Xưởng Thực Lực"),
                    Rating = Math.Clamp(GetDec(body, "rating", 4.8m), 0m, 5m),
                    YearsActive = Math.Max(0, GetInt(body, "yearsActive", 4)),
                    RepeatBuyerPct = GetDec(body, "repeatBuyerPct", 32m),
                    MoqUnits = Math.Max(1, GetInt(body, "moqUnits", 5)),
                    LeadTimeDays = Math.Max(1, GetInt(body, "leadTimeDays", 7)),
                    DefectRatePct = Math.Max(0m, GetDec(body, "defectRatePct", 1.2m)),
                    ContactChannel = GetStr(body, "contactChannel"),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterSuppliers.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterSuppliers.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy NCC #{id}.");
                entity.SupplierName = RequireNonEmpty(GetStr(body, "supplierName", entity.SupplierName), "Tên xưởng / NCC");
                entity.Platform = GetStr(body, "platform", entity.Platform);
                entity.ClusterRegion = GetStr(body, "clusterRegion", entity.ClusterRegion);
                entity.Badge = GetStr(body, "badge", entity.Badge);
                entity.Rating = Math.Clamp(GetDec(body, "rating", entity.Rating), 0m, 5m);
                entity.YearsActive = Math.Max(0, GetInt(body, "yearsActive", entity.YearsActive));
                entity.RepeatBuyerPct = GetDec(body, "repeatBuyerPct", entity.RepeatBuyerPct);
                entity.MoqUnits = Math.Max(1, GetInt(body, "moqUnits", entity.MoqUnits));
                entity.LeadTimeDays = Math.Max(1, GetInt(body, "leadTimeDays", entity.LeadTimeDays));
                entity.DefectRatePct = Math.Max(0m, GetDec(body, "defectRatePct", entity.DefectRatePct));
                entity.ContactChannel = GetStr(body, "contactChannel", entity.ContactChannel);
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterSuppliers.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterSuppliers.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "warehouses",
            Order = 4,
            Title = "04. Kho bãi & Line Vận chuyển / ĐVVC",
            ShortTitle = "Kho & Vận chuyển",
            Description = "Kho gom TQ, kho fulfillment HN/HCM/ĐN, line chính ngạch C/O Form E và ĐVVC nội địa (SPX, GHN, GHTK, J&T).",
            CodeField = "code",
            Columns = new()
            {
                new() { Key = "code", Label = "Mã Kho/ĐVVC", Type = "badge", Width = 18, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "name", Label = "Tên Kho / Đơn vị VC", Type = "text", Width = 34, Required = true },
                new() { Key = "type", Label = "Phân loại", Type = "badge", Width = 16, Required = true, OptionsCsv = "Kho TQ,Kho VN,ĐVVC TQ-VN,ĐVVC Nội địa" },
                new() { Key = "location", Label = "Địa điểm / Tuyến", Type = "text", Width = 28 },
                new() { Key = "freightRatePerKgVnd", Label = "Cước/kg", Type = "money", Width = 14 },
                new() { Key = "baseDomesticFeeVnd", Label = "Phí cơ bản", Type = "money", Width = 14 },
                new() { Key = "returnFeeVnd", Label = "Phí hoàn", Type = "money", Width = 14 },
                new() { Key = "avgTransitDays", Label = "Số ngày", Type = "number", Width = 10 },
                new() { Key = "capacityUnits", Label = "Sức chứa", Type = "number", Width = 12 },
                new() { Key = "isActive", Label = "Hoạt động", Type = "bool", Width = 11 }
            },
            CountAsync = (db, ct) => db.MasterWarehouses.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterWarehouses.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.Code, term) || ContainsTerm(x.Name, term) ||
                        ContainsTerm(x.Type, term) || ContainsTerm(x.Location, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "code"), "Mã Kho/ĐVVC").ToUpperInvariant();
                if (await db.MasterWarehouses.AnyAsync(x => x.Code.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã '{code}' đã tồn tại.");
                var entity = new MasterWarehouse
                {
                    Code = code,
                    Name = RequireNonEmpty(GetStr(body, "name"), "Tên Kho / Đơn vị VC"),
                    Type = GetStr(body, "type", "Kho VN"),
                    Location = GetStr(body, "location"),
                    FreightRatePerKgVnd = Math.Max(0m, GetDec(body, "freightRatePerKgVnd")),
                    BaseDomesticFeeVnd = Math.Max(0m, GetDec(body, "baseDomesticFeeVnd")),
                    ReturnFeeVnd = Math.Max(0m, GetDec(body, "returnFeeVnd")),
                    AvgTransitDays = Math.Max(1, GetInt(body, "avgTransitDays", 2)),
                    CapacityUnits = Math.Max(0, GetInt(body, "capacityUnits", 10000)),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterWarehouses.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterWarehouses.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy kho/ĐVVC #{id}.");
                entity.Name = RequireNonEmpty(GetStr(body, "name", entity.Name), "Tên Kho / Đơn vị VC");
                entity.Type = GetStr(body, "type", entity.Type);
                entity.Location = GetStr(body, "location", entity.Location);
                entity.FreightRatePerKgVnd = Math.Max(0m, GetDec(body, "freightRatePerKgVnd", entity.FreightRatePerKgVnd));
                entity.BaseDomesticFeeVnd = Math.Max(0m, GetDec(body, "baseDomesticFeeVnd", entity.BaseDomesticFeeVnd));
                entity.ReturnFeeVnd = Math.Max(0m, GetDec(body, "returnFeeVnd", entity.ReturnFeeVnd));
                entity.AvgTransitDays = Math.Max(1, GetInt(body, "avgTransitDays", entity.AvgTransitDays));
                entity.CapacityUnits = Math.Max(0, GetInt(body, "capacityUnits", entity.CapacityUnits));
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterWarehouses.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterWarehouses.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "channels",
            Order = 5,
            Title = "05. Kênh bán & Gian hàng TMĐT 2026",
            ShortTitle = "Kênh bán & Shop",
            Description = "Cấu hình 8 kênh bán (TikTok Shop, Shopee Mall/Thường, Lazada, Facebook, Zalo OA, Website, B2B) kèm phí và chu kỳ giải ngân.",
            CodeField = "channelCode",
            Columns = new()
            {
                new() { Key = "channelCode", Label = "Mã kênh", Type = "badge", Width = 18, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "channelName", Label = "Tên gian hàng / Kênh", Type = "text", Width = 28, Required = true },
                new() { Key = "platform", Label = "Nền tảng", Type = "badge", Width = 16, Required = true, OptionsCsv = "TikTok Shop,Shopee Mall,Shopee Thường,Lazada,Facebook,Zalo OA,Website,B2B" },
                new() { Key = "storeHandle", Label = "Handle / Store", Type = "text", Width = 28 },
                new() { Key = "commissionPct", Label = "Hoa hồng %", Type = "pct", Width = 13 },
                new() { Key = "paymentFeePct", Label = "Phí TT %", Type = "pct", Width = 12 },
                new() { Key = "freeshipXtraPct", Label = "Freeship %", Type = "pct", Width = 13 },
                new() { Key = "voucherSubsidyPct", Label = "Voucher %", Type = "pct", Width = 12 },
                new() { Key = "settlementDays", Label = "Giải ngân (ngày)", Type = "number", Width = 16 },
                new() { Key = "isActive", Label = "Đang bán", Type = "bool", Width = 11 }
            },
            CountAsync = (db, ct) => db.MasterSalesChannels.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterSalesChannels.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.ChannelCode, term) || ContainsTerm(x.ChannelName, term) ||
                        ContainsTerm(x.Platform, term) || ContainsTerm(x.StoreHandle, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "channelCode"), "Mã kênh").ToUpperInvariant();
                if (await db.MasterSalesChannels.AnyAsync(x => x.ChannelCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã kênh '{code}' đã tồn tại.");
                var entity = new MasterSalesChannel
                {
                    ChannelCode = code,
                    ChannelName = RequireNonEmpty(GetStr(body, "channelName"), "Tên gian hàng / Kênh"),
                    Platform = GetStr(body, "platform", "TikTok Shop"),
                    StoreHandle = GetStr(body, "storeHandle"),
                    CommissionPct = GetDec(body, "commissionPct"),
                    PaymentFeePct = GetDec(body, "paymentFeePct"),
                    FreeshipXtraPct = GetDec(body, "freeshipXtraPct"),
                    VoucherSubsidyPct = GetDec(body, "voucherSubsidyPct"),
                    SettlementDays = Math.Max(1, GetInt(body, "settlementDays", 7)),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterSalesChannels.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterSalesChannels.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy kênh bán #{id}.");
                entity.ChannelName = RequireNonEmpty(GetStr(body, "channelName", entity.ChannelName), "Tên gian hàng / Kênh");
                entity.Platform = GetStr(body, "platform", entity.Platform);
                entity.StoreHandle = GetStr(body, "storeHandle", entity.StoreHandle);
                entity.CommissionPct = GetDec(body, "commissionPct", entity.CommissionPct);
                entity.PaymentFeePct = GetDec(body, "paymentFeePct", entity.PaymentFeePct);
                entity.FreeshipXtraPct = GetDec(body, "freeshipXtraPct", entity.FreeshipXtraPct);
                entity.VoucherSubsidyPct = GetDec(body, "voucherSubsidyPct", entity.VoucherSubsidyPct);
                entity.SettlementDays = Math.Max(1, GetInt(body, "settlementDays", entity.SettlementDays));
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterSalesChannels.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterSalesChannels.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "customers",
            Order = 6,
            Title = "06. Khách hàng & Danh sách Đen (Blacklist COD)",
            ShortTitle = "Khách & Blacklist COD",
            Description = "Theo dõi lịch sử giao/hoàn từng khách B2C/B2B/VIP, tự động cảnh báo Blacklist COD để ép chuyển VietQR.",
            CodeField = "customerCode",
            Columns = new()
            {
                new() { Key = "customerCode", Label = "Mã KH", Type = "badge", Width = 12, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "fullName", Label = "Tên KH / Công ty", Type = "text", Width = 28, Required = true },
                new() { Key = "phone", Label = "SĐT (Masked)", Type = "text", Width = 15, Required = true },
                new() { Key = "province", Label = "Tỉnh/Thành", Type = "text", Width = 18 },
                new() { Key = "customerType", Label = "Nhóm", Type = "badge", Width = 10, OptionsCsv = "B2C,B2B,VIP" },
                new() { Key = "totalOrders", Label = "Tổng đơn", Type = "number", Width = 10 },
                new() { Key = "deliveredOrders", Label = "Giao OK", Type = "number", Width = 10 },
                new() { Key = "returnedOrders", Label = "Hoàn COD", Type = "number", Width = 10 },
                new() { Key = "totalSpentVnd", Label = "Tổng chi tiêu", Type = "money", Width = 16 },
                new() { Key = "codRiskScore", Label = "Risk Score", Type = "number", Width = 11 },
                new() { Key = "isBlacklisted", Label = "Blacklist COD", Type = "bool", Width = 14 },
                new() { Key = "notes", Label = "Ghi chú", Type = "text", Width = 34 }
            },
            CountAsync = (db, ct) => db.MasterCustomers.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterCustomers.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.CustomerCode, term) || ContainsTerm(PublicPrivacy.Field("fullName", x.FullName), term) ||
                        ContainsTerm(PublicPrivacy.Field("phone", x.Phone), term) || ContainsTerm(x.Province, term) ||
                        ContainsTerm(x.CustomerType, term) || ContainsTerm(PublicPrivacy.Field("notes", x.Notes), term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "customerCode"), "Mã KH").ToUpperInvariant();
                if (await db.MasterCustomers.AnyAsync(x => x.CustomerCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã khách hàng '{code}' đã tồn tại.");
                var entity = new MasterCustomer
                {
                    CustomerCode = code,
                    FullName = RequireNonEmpty(GetStr(body, "fullName"), "Tên khách hàng"),
                    Phone = RequireNonEmpty(GetStr(body, "phone"), "Số điện thoại"),
                    Province = GetStr(body, "province", "TP. Hồ Chí Minh"),
                    CustomerType = GetStr(body, "customerType", "B2C"),
                    TotalOrders = Math.Max(0, GetInt(body, "totalOrders")),
                    DeliveredOrders = Math.Max(0, GetInt(body, "deliveredOrders")),
                    ReturnedOrders = Math.Max(0, GetInt(body, "returnedOrders")),
                    TotalSpentVnd = Math.Max(0m, GetDec(body, "totalSpentVnd")),
                    CodRiskScore = Math.Clamp(GetInt(body, "codRiskScore", 15), 0, 100),
                    IsBlacklisted = GetBool(body, "isBlacklisted", false),
                    Notes = GetStr(body, "notes"),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterCustomers.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterCustomers.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy khách hàng #{id}.");
                entity.FullName = RequireNonEmpty(GetStr(body, "fullName", entity.FullName), "Tên khách hàng");
                entity.Phone = RequireNonEmpty(GetStr(body, "phone", entity.Phone), "Số điện thoại");
                entity.Province = GetStr(body, "province", entity.Province);
                entity.CustomerType = GetStr(body, "customerType", entity.CustomerType);
                entity.TotalOrders = Math.Max(0, GetInt(body, "totalOrders", entity.TotalOrders));
                entity.DeliveredOrders = Math.Max(0, GetInt(body, "deliveredOrders", entity.DeliveredOrders));
                entity.ReturnedOrders = Math.Max(0, GetInt(body, "returnedOrders", entity.ReturnedOrders));
                entity.TotalSpentVnd = Math.Max(0m, GetDec(body, "totalSpentVnd", entity.TotalSpentVnd));
                entity.CodRiskScore = Math.Clamp(GetInt(body, "codRiskScore", entity.CodRiskScore), 0, 100);
                entity.IsBlacklisted = GetBool(body, "isBlacklisted", entity.IsBlacklisted);
                entity.Notes = GetStr(body, "notes", entity.Notes);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterCustomers.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterCustomers.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "koc-creators",
            Order = 7,
            Title = "07. Hồ sơ KOC / Affiliate & Gói Booking",
            ShortTitle = "KOC & Affiliate",
            Description = "Danh bạ KOC theo kênh, tỷ lệ hoa hồng, thuế khấu trừ NĐ 117 (7%) / TNCN (10%), phí booking và ROAS bình quân.",
            CodeField = "creatorCode",
            Columns = new()
            {
                new() { Key = "creatorCode", Label = "Mã KOC", Type = "badge", Width = 12, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "creatorName", Label = "Tên KOC / Creator", Type = "text", Width = 26, Required = true },
                new() { Key = "channelPlatform", Label = "Nền tảng", Type = "badge", Width = 16, OptionsCsv = "TikTok Shop,Shopee Live,Facebook Reels,YouTube Shorts,Lazada Live" },
                new() { Key = "handle", Label = "Handle", Type = "text", Width = 22, Required = true },
                new() { Key = "followersCount", Label = "Followers", Type = "number", Width = 13 },
                new() { Key = "commissionPct", Label = "Hoa hồng %", Type = "pct", Width = 13 },
                new() { Key = "pitTaxPct", Label = "Thuế %", Type = "pct", Width = 11 },
                new() { Key = "bookingFeeVnd", Label = "Phí Booking", Type = "money", Width = 15 },
                new() { Key = "avgRoas", Label = "ROAS TB", Type = "number", Width = 10 },
                new() { Key = "status", Label = "Trạng thái", Type = "badge", Width = 16, OptionsCsv = "Đang hợp tác,Thử nghiệm,Tạm dừng" }
            },
            CountAsync = (db, ct) => db.MasterKocCreators.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterKocCreators.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.CreatorCode, term) || ContainsTerm(PublicPrivacy.Field("creatorName", x.CreatorName), term) ||
                        ContainsTerm(x.ChannelPlatform, term) || ContainsTerm(x.Handle, term) ||
                        ContainsTerm(x.Status, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "creatorCode"), "Mã KOC").ToUpperInvariant();
                if (await db.MasterKocCreators.AnyAsync(x => x.CreatorCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã KOC '{code}' đã tồn tại.");
                var entity = new MasterKocCreator
                {
                    CreatorCode = code,
                    CreatorName = RequireNonEmpty(GetStr(body, "creatorName"), "Tên KOC"),
                    ChannelPlatform = GetStr(body, "channelPlatform", "TikTok Shop"),
                    Handle = RequireNonEmpty(GetStr(body, "handle"), "Handle"),
                    FollowersCount = Math.Max(0, GetInt(body, "followersCount")),
                    CommissionPct = GetDec(body, "commissionPct", 15m),
                    PitTaxPct = GetDec(body, "pitTaxPct", 7m),
                    BookingFeeVnd = Math.Max(0m, GetDec(body, "bookingFeeVnd")),
                    AvgRoas = GetDec(body, "avgRoas", 4.0m),
                    Status = GetStr(body, "status", "Đang hợp tác"),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterKocCreators.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterKocCreators.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy KOC #{id}.");
                entity.CreatorName = RequireNonEmpty(GetStr(body, "creatorName", entity.CreatorName), "Tên KOC");
                entity.ChannelPlatform = GetStr(body, "channelPlatform", entity.ChannelPlatform);
                entity.Handle = RequireNonEmpty(GetStr(body, "handle", entity.Handle), "Handle");
                entity.FollowersCount = Math.Max(0, GetInt(body, "followersCount", entity.FollowersCount));
                entity.CommissionPct = GetDec(body, "commissionPct", entity.CommissionPct);
                entity.PitTaxPct = GetDec(body, "pitTaxPct", entity.PitTaxPct);
                entity.BookingFeeVnd = Math.Max(0m, GetDec(body, "bookingFeeVnd", entity.BookingFeeVnd));
                entity.AvgRoas = GetDec(body, "avgRoas", entity.AvgRoas);
                entity.Status = GetStr(body, "status", entity.Status);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterKocCreators.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterKocCreators.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "price-combos",
            Order = 8,
            Title = "08. Bảng giá & Gói Combo Tăng AOV",
            ShortTitle = "Bảng giá & Combo",
            Description = "Chiến lược ghép Combo (như B2B Sổ + 12 Bút 149k) giúp biến SKU giá rẻ bẫy đỏ thành đơn hàng lãi ròng cao.",
            CodeField = "priceCode",
            Columns = new()
            {
                new() { Key = "priceCode", Label = "Mã Bảng giá", Type = "badge", Width = 18, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "comboName", Label = "Tên Combo / Gói giá", Type = "text", Width = 36, Required = true },
                new() { Key = "targetChannel", Label = "Kênh áp dụng", Type = "badge", Width = 15, OptionsCsv = "TikTok Shop,Shopee Mall,Shopee Thường,Lazada,Facebook,Zalo OA,Website,B2B" },
                new() { Key = "skuComposition", Label = "Thành phần SKU", Type = "text", Width = 32 },
                new() { Key = "baseCostVnd", Label = "Tổng giá vốn", Type = "money", Width = 15 },
                new() { Key = "salePriceVnd", Label = "Giá bán Combo", Type = "money", Width = 15 },
                new() { Key = "grossMarginPct", Label = "Biên gộp %", Type = "pct", Width = 12 },
                new() { Key = "promoType", Label = "Loại CTKM", Type = "badge", Width = 18 },
                new() { Key = "validFrom", Label = "Từ ngày", Type = "text", Width = 12 },
                new() { Key = "validTo", Label = "Đến ngày", Type = "text", Width = 12 },
                new() { Key = "isActive", Label = "Đang áp dụng", Type = "bool", Width = 12 }
            },
            CountAsync = (db, ct) => db.MasterPriceCombos.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterPriceCombos.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.PriceCode, term) || ContainsTerm(x.ComboName, term) ||
                        ContainsTerm(x.TargetChannel, term) || ContainsTerm(x.SkuComposition, term) ||
                        ContainsTerm(x.PromoType, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "priceCode"), "Mã Bảng giá").ToUpperInvariant();
                if (await db.MasterPriceCombos.AnyAsync(x => x.PriceCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã bảng giá '{code}' đã tồn tại.");
                var baseCost = Math.Max(0m, GetDec(body, "baseCostVnd"));
                var salePrice = Math.Max(1m, GetDec(body, "salePriceVnd", 149000m));
                var margin = GetDec(body, "grossMarginPct", salePrice > 0 ? Math.Round(((salePrice - baseCost) / salePrice) * 100m, 1) : 0m);
                var entity = new MasterPriceCombo
                {
                    PriceCode = code,
                    ComboName = RequireNonEmpty(GetStr(body, "comboName"), "Tên Combo / Gói giá"),
                    TargetChannel = GetStr(body, "targetChannel", "TikTok Shop"),
                    SkuComposition = GetStr(body, "skuComposition"),
                    BaseCostVnd = baseCost,
                    SalePriceVnd = salePrice,
                    GrossMarginPct = margin,
                    PromoType = GetStr(body, "promoType", "Combo tăng AOV"),
                    ValidFrom = GetStr(body, "validFrom", "2026-01-01"),
                    ValidTo = GetStr(body, "validTo", "2026-12-31"),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterPriceCombos.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterPriceCombos.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy bảng giá #{id}.");
                entity.ComboName = RequireNonEmpty(GetStr(body, "comboName", entity.ComboName), "Tên Combo / Gói giá");
                entity.TargetChannel = GetStr(body, "targetChannel", entity.TargetChannel);
                entity.SkuComposition = GetStr(body, "skuComposition", entity.SkuComposition);
                entity.BaseCostVnd = Math.Max(0m, GetDec(body, "baseCostVnd", entity.BaseCostVnd));
                entity.SalePriceVnd = Math.Max(1m, GetDec(body, "salePriceVnd", entity.SalePriceVnd));
                entity.GrossMarginPct = GetDec(body, "grossMarginPct",
                    entity.SalePriceVnd > 0 ? Math.Round(((entity.SalePriceVnd - entity.BaseCostVnd) / entity.SalePriceVnd) * 100m, 1) : 0m);
                entity.PromoType = GetStr(body, "promoType", entity.PromoType);
                entity.ValidFrom = GetStr(body, "validFrom", entity.ValidFrom);
                entity.ValidTo = GetStr(body, "validTo", entity.ValidTo);
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterPriceCombos.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterPriceCombos.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "tax-fx-rules",
            Order = 9,
            Title = "09. Biểu thuế 2026, Tỷ giá CNY & Định phí",
            ShortTitle = "Thuế 2026 & Tỷ giá",
            Description = "7 chế độ thuế TMĐT Việt Nam 2026, khấu trừ KOC 7%/10%, thuế nhà thầu Ads FCT và tỷ giá/định phí đóng gói.",
            CodeField = "ruleCode",
            Columns = new()
            {
                new() { Key = "ruleCode", Label = "Mã quy tắc", Type = "badge", Width = 18, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "ruleName", Label = "Tên biểu thuế / Định phí", Type = "text", Width = 40, Required = true },
                new() { Key = "regimeType", Label = "Loại chế độ", Type = "badge", Width = 22, Required = true },
                new() { Key = "cnyVndRate", Label = "Tỷ giá CNY", Type = "money", Width = 13 },
                new() { Key = "vatPct", Label = "VAT %", Type = "pct", Width = 10 },
                new() { Key = "pitOrCitPct", Label = "TNCN/TNDN %", Type = "pct", Width = 14 },
                new() { Key = "defaultAdsPct", Label = "Ads chuẩn %", Type = "pct", Width = 13 },
                new() { Key = "packagingCostVnd", Label = "Đóng gói/đơn", Type = "money", Width = 14 },
                new() { Key = "effectiveYear", Label = "Năm", Type = "number", Width = 9 },
                new() { Key = "isActive", Label = "Hiệu lực", Type = "bool", Width = 10 }
            },
            CountAsync = (db, ct) => db.MasterTaxFxRules.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterTaxFxRules.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.RuleCode, term) || ContainsTerm(x.RuleName, term) ||
                        ContainsTerm(x.RegimeType, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "ruleCode"), "Mã quy tắc").ToUpperInvariant();
                if (await db.MasterTaxFxRules.AnyAsync(x => x.RuleCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã quy tắc '{code}' đã tồn tại.");
                var entity = new MasterTaxFxRule
                {
                    RuleCode = code,
                    RuleName = RequireNonEmpty(GetStr(body, "ruleName"), "Tên biểu thuế"),
                    RegimeType = GetStr(body, "regimeType", "CORP_SMALL_17"),
                    CnyVndRate = GetDec(body, "cnyVndRate", 3550m),
                    VatPct = GetDec(body, "vatPct", 8m),
                    PitOrCitPct = GetDec(body, "pitOrCitPct", 17m),
                    DefaultAdsPct = GetDec(body, "defaultAdsPct", 14m),
                    PackagingCostVnd = GetDec(body, "packagingCostVnd", 3500m),
                    EffectiveYear = GetInt(body, "effectiveYear", 2026),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterTaxFxRules.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterTaxFxRules.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy quy tắc thuế #{id}.");
                entity.RuleName = RequireNonEmpty(GetStr(body, "ruleName", entity.RuleName), "Tên biểu thuế");
                entity.RegimeType = GetStr(body, "regimeType", entity.RegimeType);
                entity.CnyVndRate = GetDec(body, "cnyVndRate", entity.CnyVndRate);
                entity.VatPct = GetDec(body, "vatPct", entity.VatPct);
                entity.PitOrCitPct = GetDec(body, "pitOrCitPct", entity.PitOrCitPct);
                entity.DefaultAdsPct = GetDec(body, "defaultAdsPct", entity.DefaultAdsPct);
                entity.PackagingCostVnd = GetDec(body, "packagingCostVnd", entity.PackagingCostVnd);
                entity.EffectiveYear = GetInt(body, "effectiveYear", entity.EffectiveYear);
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterTaxFxRules.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterTaxFxRules.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        },
        new MasterDescriptor
        {
            Key = "return-sla-templates",
            Order = 10,
            Title = "10. Lý do Hoàn/Hủy, SLA & Mẫu ZNS / Email",
            ShortTitle = "Hoàn, SLA & Mẫu ZNS",
            Description = "Chuẩn hóa mã lý do hoàn COD, định mức SLA đóng gói/CSKH và kịch bản tin nhắn ZNS/Email tự động.",
            CodeField = "templateCode",
            Columns = new()
            {
                new() { Key = "templateCode", Label = "Mã mẫu", Type = "badge", Width = 16, Required = true, ReadOnlyOnEdit = true },
                new() { Key = "category", Label = "Phân loại", Type = "badge", Width = 14, Required = true, OptionsCsv = "Lý do hoàn,SLA,Mẫu ZNS,Mẫu Email" },
                new() { Key = "title", Label = "Tiêu đề quy tắc / Mẫu", Type = "text", Width = 34, Required = true },
                new() { Key = "slaHours", Label = "SLA (giờ)", Type = "number", Width = 11 },
                new() { Key = "triggerEvent", Label = "Sự kiện kích hoạt", Type = "text", Width = 24 },
                new() { Key = "contentPreview", Label = "Nội dung / Hướng xử lý", Type = "text", Width = 46 },
                new() { Key = "isActive", Label = "Kích hoạt", Type = "bool", Width = 11 }
            },
            CountAsync = (db, ct) => db.MasterReturnSlaTemplates.CountAsync(ct),
            FetchFilteredAsync = async (db, q, ct) =>
            {
                var list = await db.MasterReturnSlaTemplates.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim();
                    list = list.Where(x =>
                        ContainsTerm(x.TemplateCode, term) || ContainsTerm(x.Category, term) ||
                        ContainsTerm(x.Title, term) || ContainsTerm(x.TriggerEvent, term) ||
                        ContainsTerm(x.ContentPreview, term)).ToList();
                }
                return list.Cast<object>().ToList();
            },
            CreateAsync = async (db, body, ct) =>
            {
                var code = RequireNonEmpty(GetStr(body, "templateCode"), "Mã mẫu").ToUpperInvariant();
                if (await db.MasterReturnSlaTemplates.AnyAsync(x => x.TemplateCode.ToLower() == code.ToLower(), ct))
                    throw new MasterCrudException(400, $"Mã mẫu '{code}' đã tồn tại.");
                var entity = new MasterReturnSlaTemplate
                {
                    TemplateCode = code,
                    Category = GetStr(body, "category", "Mẫu ZNS"),
                    Title = RequireNonEmpty(GetStr(body, "title"), "Tiêu đề"),
                    SlaHours = Math.Max(1, GetInt(body, "slaHours", 24)),
                    TriggerEvent = GetStr(body, "triggerEvent", "Thủ công"),
                    ContentPreview = GetStr(body, "contentPreview"),
                    IsActive = GetBool(body, "isActive", true),
                    UpdatedAtUtc = DateTime.UtcNow
                };
                db.MasterReturnSlaTemplates.Add(entity);
                await db.SaveChangesAsync(ct);
                return entity;
            },
            UpdateAsync = async (db, id, body, ct) =>
            {
                var entity = await db.MasterReturnSlaTemplates.FirstOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new MasterCrudException(404, $"Không tìm thấy mẫu #{id}.");
                entity.Category = GetStr(body, "category", entity.Category);
                entity.Title = RequireNonEmpty(GetStr(body, "title", entity.Title), "Tiêu đề");
                entity.SlaHours = Math.Max(1, GetInt(body, "slaHours", entity.SlaHours));
                entity.TriggerEvent = GetStr(body, "triggerEvent", entity.TriggerEvent);
                entity.ContentPreview = GetStr(body, "contentPreview", entity.ContentPreview);
                entity.IsActive = GetBool(body, "isActive", entity.IsActive);
                entity.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return entity;
            },
            DeleteAsync = async (db, id, ct) =>
            {
                var entity = await db.MasterReturnSlaTemplates.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity == null) return false;
                db.MasterReturnSlaTemplates.Remove(entity);
                await db.SaveChangesAsync(ct);
                return true;
            }
        }
    };
}
