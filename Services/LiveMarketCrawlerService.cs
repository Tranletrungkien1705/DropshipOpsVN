using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DropshipOpsVN.Services;

/// <summary>
/// Dịch vụ quét thị trường đa nguồn thực tế:
/// 1. Lấy tỷ giá CNY/VND &amp; USD/VND trực tiếp từ open.er-api.com
/// 2. Thu thập tín hiệu tin tức TMĐT &amp; Logistics Việt Nam từ Google News RSS (XDocument chống XXE, 256KB cap, 8s timeout, fallback khi offline)
/// 3. Chấm điểm lại toàn bộ 120 SKU và lưu nhật ký vào MarketScanLogs + MarketTrendAlerts (tối đa 30 bản ghi).
/// </summary>
public sealed class LiveMarketCrawlerService
{
    public const int CooldownSeconds = 10;
    private const int MaxStoredLogs = 30;
    private const int MaxStoredAlerts = 30;
    private const int MaxRssBytes = 256 * 1024;
    private const string GoogleNewsVnRssUrl =
        "https://news.google.com/rss/search?q=TikTok+Shop+OR+Shopee+OR+nh%E1%BA%ADp+h%C3%A0ng+1688+Vi%E1%BB%87t+Nam&hl=vi&gl=VN&ceid=VN:vi";

    private readonly IHttpClientFactory _httpFactory;
    private readonly IHostEnvironment _env;
    private readonly ILogger<LiveMarketCrawlerService> _logger;
    private readonly SourcingIntelligenceService _intelligence;
    private readonly SemaphoreSlim _scanLock = new(1, 1);
    private DateTime _lastScanUtc = DateTime.MinValue;

    public LiveMarketCrawlerService(
        IHttpClientFactory httpFactory,
        IHostEnvironment env,
        ILogger<LiveMarketCrawlerService> logger)
        : this(httpFactory, env, logger, new SourcingIntelligenceService())
    {
    }

    [ActivatorUtilitiesConstructor]
    public LiveMarketCrawlerService(
        IHttpClientFactory httpFactory,
        IHostEnvironment env,
        ILogger<LiveMarketCrawlerService> logger,
        SourcingIntelligenceService intelligence)
    {
        _httpFactory = httpFactory;
        _env = env;
        _logger = logger;
        _intelligence = intelligence;
    }

    public async Task<SourcingScannerResponse> GetScannerStatusAsync(
        AppDbContext db,
        ISourcingCalculatorService calc,
        LiveFxRateService fxService,
        DatabaseReadyState readyState,
        CancellationToken ct = default)
    {
        if (!readyState.IsReady)
        {
            return new SourcingScannerResponse
            {
                WarmingUp = true,
                LastError = readyState.LastError,
                CooldownSeconds = CooldownSeconds
            };
        }

        var liveFx = await fxService.GetLiveFxAsync(false, ct);
        var options = calc.NormalizeOptions(liveFx.CnyToVnd, "retail", "tiktok_affiliate", 15m);
        var offers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var evaluated = offers.Select(o => calc.Evaluate(o, options)).ToList();

        var (winners, traps, avgWinnerMargin, topMovers) = AnalyzeCatalog(evaluated);
        var recentLogs = await LoadRecentLogsAsync(db, ct);
        var trendAlerts = await LoadRecentAlertsAsync(db, ct);

        var elapsedSec = (DateTime.UtcNow - _lastScanUtc).TotalSeconds;
        var remaining = _lastScanUtc == DateTime.MinValue || elapsedSec >= CooldownSeconds
            ? 0
            : (int)Math.Ceiling(CooldownSeconds - elapsedSec);

        return new SourcingScannerResponse
        {
            WarmingUp = false,
            Throttled = false,
            CooldownRemainingSeconds = remaining,
            CooldownSeconds = CooldownSeconds,
            LiveFx = liveFx,
            TotalSkus = evaluated.Count,
            WinnerCount = winners.Count,
            TrapCount = traps.Count,
            AvgWinnerMarginPct = avgWinnerMargin,
            NewsFeedStatus = trendAlerts.Any(a => a.IsLiveFeed)
                ? "Đã đồng bộ Google News VN Live"
                : "Đang dùng tín hiệu thị trường nền",
            TopMovers = topMovers,
            TrendAlerts = trendAlerts,
            RecentLogs = recentLogs
        };
    }

    public async Task<SourcingScannerResponse> RunLiveScanAsync(
        AppDbContext db,
        ISourcingCalculatorService calc,
        LiveFxRateService fxService,
        DatabaseReadyState readyState,
        CancellationToken ct = default)
    {
        if (!readyState.IsReady)
        {
            return new SourcingScannerResponse
            {
                WarmingUp = true,
                LastError = readyState.LastError,
                CooldownSeconds = CooldownSeconds
            };
        }

        await _scanLock.WaitAsync(ct);
        try
        {
            var now = DateTime.UtcNow;
            var elapsedSec = (now - _lastScanUtc).TotalSeconds;
            if (!_env.IsEnvironment("Testing") &&
                _lastScanUtc != DateTime.MinValue &&
                elapsedSec < CooldownSeconds)
            {
                var remaining = Math.Max(1, (int)Math.Ceiling(CooldownSeconds - elapsedSec));
                var liveFxCached = await fxService.GetLiveFxAsync(false, ct);
                var optsCached = calc.NormalizeOptions(liveFxCached.CnyToVnd, "retail", "tiktok_affiliate", 15m);
                var offersCached = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
                var evalCached = offersCached.Select(o => calc.Evaluate(o, optsCached)).ToList();
                var (wCached, tCached, avgCached, moversCached) = AnalyzeCatalog(evalCached);

                return new SourcingScannerResponse
                {
                    WarmingUp = false,
                    Throttled = true,
                    CooldownRemainingSeconds = remaining,
                    CooldownSeconds = CooldownSeconds,
                    Message = $"Hệ thống vừa quét cách đây {Math.Floor(elapsedSec):0}s, trả về kết quả mới nhất (chờ {remaining}s để quét lại).",
                    LiveFx = liveFxCached,
                    TotalSkus = evalCached.Count,
                    WinnerCount = wCached.Count,
                    TrapCount = tCached.Count,
                    AvgWinnerMarginPct = avgCached,
                    NewsFeedStatus = "Dữ liệu quét gần nhất",
                    TopMovers = moversCached,
                    TrendAlerts = await LoadRecentAlertsAsync(db, ct),
                    RecentLogs = await LoadRecentLogsAsync(db, ct)
                };
            }

            var sw = Stopwatch.StartNew();

            // 1. Live FX
            var liveFx = await fxService.GetLiveFxAsync(true, ct);

            // 2. Live Google News VN RSS (an toàn SSRF + XXE + fallback offline)
            var (fetchedAlerts, newsStatus) = await FetchVietnamEcommerceNewsAsync(ct);
            var persistedNewSignals = 0;

            if (fetchedAlerts.Count > 0)
            {
                var existingTitles = new HashSet<string>(
                    await db.MarketTrendAlerts.AsNoTracking().Select(x => x.Title).ToListAsync(ct),
                    StringComparer.OrdinalIgnoreCase);

                var toInsert = fetchedAlerts
                    .Where(a => !existingTitles.Contains(a.Title))
                    .ToList();

                if (toInsert.Count > 0)
                {
                    db.MarketTrendAlerts.AddRange(toInsert);
                    await db.SaveChangesAsync(ct);
                    persistedNewSignals = toInsert.Count;

                    var staleAlerts = await db.MarketTrendAlerts
                        .OrderByDescending(x => x.PublishedAtUtc)
                        .ThenByDescending(x => x.Id)
                        .Skip(MaxStoredAlerts)
                        .ToListAsync(ct);

                    if (staleAlerts.Count > 0)
                    {
                        db.MarketTrendAlerts.RemoveRange(staleAlerts);
                        await db.SaveChangesAsync(ct);
                    }
                }
            }

            // 3. Re-score ALL SKUs with live FX
            var options = calc.NormalizeOptions(liveFx.CnyToVnd, "retail", "tiktok_affiliate", 15m);
            var offers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
            var evaluated = offers.Select(o => calc.Evaluate(o, options)).ToList();
            var (winners, traps, avgWinnerMargin, topMovers) = AnalyzeCatalog(evaluated);
            sw.Stop();

            var topWinner = winners
                .OrderByDescending(x => x.NetMarginPct)
                .ThenByDescending(x => x.TrustScore)
                .FirstOrDefault();

            var totalAlerts = await db.MarketTrendAlerts.CountAsync(ct);
            var summaryText = topWinner != null
                ? $"Tỷ giá {liveFx.CnyToVnd:N0}đ/CNY: {winners.Count}/{evaluated.Count} SKU đạt chuẩn NÊN LÀM; dẫn đầu {topWinner.SkuCode} (biên {topWinner.NetMarginPct:0.0}%, lãi {topWinner.NetProfitVnd:N0}đ/đơn). Tin thị trường: +{persistedNewSignals} tín hiệu mới (tổng {totalAlerts})."
                : $"Tỷ giá {liveFx.CnyToVnd:N0}đ/CNY: đã quét {evaluated.Count} SKU, phát hiện {traps.Count} bẫy đại dương đỏ.";

            var newLog = new MarketScanLog
            {
                TriggerSource = "Quét đa nguồn công khai",
                CnyRateUsed = liveFx.CnyToVnd,
                UsdRateUsed = liveFx.UsdToVnd,
                TotalSkusScanned = evaluated.Count,
                WinnerCount = winners.Count,
                TrapCount = traps.Count,
                TrendSignalsFound = fetchedAlerts.Count > 0 ? fetchedAlerts.Count : totalAlerts,
                AvgWinnerMarginPct = avgWinnerMargin,
                TopOpportunitySku = topWinner?.SkuCode ?? string.Empty,
                TopOpportunitySummary = summaryText.Length > 500 ? summaryText[..500] : summaryText,
                HighlightsJson = JsonSerializer.Serialize(topMovers),
                Status = "Success",
                DurationMs = Math.Max(1, (int)sw.ElapsedMilliseconds),
                ScannedAtUtc = DateTime.UtcNow
            };

            db.MarketScanLogs.Add(newLog);
            await db.SaveChangesAsync(ct);

            var staleLogs = await db.MarketScanLogs
                .OrderByDescending(x => x.ScannedAtUtc)
                .ThenByDescending(x => x.Id)
                .Skip(MaxStoredLogs)
                .ToListAsync(ct);
            if (staleLogs.Count > 0)
            {
                db.MarketScanLogs.RemoveRange(staleLogs);
                await db.SaveChangesAsync(ct);
            }

            _lastScanUtc = DateTime.UtcNow;

            return new SourcingScannerResponse
            {
                WarmingUp = false,
                Throttled = false,
                CooldownRemainingSeconds = CooldownSeconds,
                CooldownSeconds = CooldownSeconds,
                Message = $"Đã quét {evaluated.Count} SKU theo tỷ giá {liveFx.CnyToVnd:N0}đ/CNY ({newsStatus}).",
                LiveFx = liveFx,
                TotalSkus = evaluated.Count,
                WinnerCount = winners.Count,
                TrapCount = traps.Count,
                AvgWinnerMarginPct = avgWinnerMargin,
                NewsFeedStatus = newsStatus,
                TopMovers = topMovers,
                TrendAlerts = await LoadRecentAlertsAsync(db, ct),
                RecentLogs = await LoadRecentLogsAsync(db, ct)
            };
        }
        finally
        {
            _scanLock.Release();
        }
    }

    public async Task<CompetitorProbeResponseDto> ProbeCompetitorsLiveAsync(
        string query,
        string? category,
        CancellationToken ct = default)
    {
        var cleanQuery = (query ?? string.Empty).Trim();
        if (cleanQuery.Length > 120) cleanQuery = cleanQuery[..120].Trim();

        var nowUtc = DateTime.UtcNow;
        var (matchedCategory, competitors, baseline, searchLinks) = _intelligence.BuildProbeBaseline(cleanQuery, category);

        if (_env.IsEnvironment("Testing"))
        {
            return new CompetitorProbeResponseDto
            {
                Query = cleanQuery,
                MatchedCategory = matchedCategory,
                FetchedAtUtc = nowUtc,
                IsLive = false,
                LiveSourceSummary = "Chế độ kiểm thử (dữ liệu nền 2025–2026 + link tra cứu trực tiếp)",
                Competitors = competitors,
                LiveSignals = new()
                {
                    new()
                    {
                        Title = $"Tổng hợp mặt bằng giá '{cleanQuery}' trên Shopee, TikTok Shop & Lazada (2025–2026)",
                        Source = "DropshipOpsVN Market Baseline",
                        Url = searchLinks.FirstOrDefault()?.Url ?? "https://shopee.vn",
                        PublishedAtUtc = nowUtc.AddHours(-1),
                        AngleTag = "Giá bán & Đối thủ sàn"
                    },
                    new()
                    {
                        Title = $"Rà soát lỗi 1–2★, nguồn tổng kho VN và quy chuẩn pháp lý nhóm {matchedCategory}",
                        Source = "DropshipOpsVN Ops Baseline",
                        Url = searchLinks.Skip(1).FirstOrDefault()?.Url ?? "https://www.tiktok.com",
                        PublishedAtUtc = nowUtc.AddHours(-2),
                        AngleTag = "Chất lượng & Tổng kho"
                    }
                },
                MarketBaseline = baseline,
                SearchLinks = searchLinks
            };
        }

        var priceRssUrl =
            $"https://news.google.com/rss/search?q={Uri.EscapeDataString($"{cleanQuery} shopee OR tiktok OR lazada OR giá bán")}&hl=vi&gl=VN&ceid=VN:vi";
        var qualityRssUrl =
            $"https://news.google.com/rss/search?q={Uri.EscapeDataString($"{cleanQuery} thương hiệu OR đánh giá OR thị trường")}&hl=vi&gl=VN&ceid=VN:vi";

        var priceTask = FetchProbeRssAngleAsync(priceRssUrl, "Giá bán & Đối thủ sàn", nowUtc, ct);
        var qualityTask = FetchProbeRssAngleAsync(qualityRssUrl, "Chất lượng & Tổng kho", nowUtc, ct);
        await Task.WhenAll(priceTask, qualityTask);

        var combined = priceTask.Result.Signals
            .Concat(qualityTask.Result.Signals)
            .GroupBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderByDescending(s => s.PublishedAtUtc)
            .Take(12)
            .ToList();

        var anyLiveSucceeded = priceTask.Result.Succeeded || qualityTask.Result.Succeeded;
        var summary = combined.Count > 0
            ? $"Đã quét Google News VN Live ({combined.Count} tín hiệu từ 2 góc độ giá & chất lượng)"
            : (anyLiveSucceeded
                ? "Đã kết nối Google News VN Live (chưa có tin mới khớp từ khóa, hiển thị dữ liệu nền 2025–2026)"
                : "Không thể kết nối Google News VN RSS (hiển thị dữ liệu nền 2025–2026 & link tra cứu trực tiếp)");

        return new CompetitorProbeResponseDto
        {
            Query = cleanQuery,
            MatchedCategory = matchedCategory,
            FetchedAtUtc = nowUtc,
            IsLive = combined.Count > 0 || anyLiveSucceeded,
            LiveSourceSummary = summary,
            Competitors = competitors,
            LiveSignals = combined,
            MarketBaseline = baseline,
            SearchLinks = searchLinks
        };
    }

    private async Task<(List<LiveCompetitorSignalDto> Signals, bool Succeeded)> FetchProbeRssAngleAsync(
        string rssUrl,
        string angleTag,
        DateTime nowUtc,
        CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(4500));

            var client = _httpFactory.CreateClient("ExternalOps");
            using var resp = await client.GetAsync(rssUrl, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                return (new(), false);
            }

            var xml = await HttpReadHelper.ReadBoundedStringAsync(resp, MaxRssBytes, timeoutCts.Token);
            var parsed = ParseProbeRssSafely(xml, angleTag, nowUtc);
            return (parsed, true);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không thể lấy Google News VN RSS cho góc '{AngleTag}'.", angleTag);
            return (new(), false);
        }
    }

    public static List<LiveCompetitorSignalDto> ParseProbeRssSafely(string xmlContent, string angleTag, DateTime nowUtc)
    {
        return ParseRssEntriesSafely(xmlContent, 8, nowUtc)
            .Select(e => new LiveCompetitorSignalDto
            {
                Title = e.Title,
                Source = e.Source,
                Url = e.Url,
                PublishedAtUtc = e.PublishedAtUtc,
                AngleTag = angleTag
            })
            .ToList();
    }

    public async Task<(List<MarketTrendAlert> Alerts, string Status)> FetchVietnamEcommerceNewsAsync(CancellationToken ct = default)
    {
        if (_env.IsEnvironment("Testing"))
        {
            return (BuildFallbackAlerts(DateTime.UtcNow, isLiveFeed: false), "Chế độ kiểm thử (Fallback tín hiệu VN)");
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));

            var client = _httpFactory.CreateClient("ExternalOps");
            using var resp = await client.GetAsync(GoogleNewsVnRssUrl, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"HTTP {(int)resp.StatusCode} từ Google News VN RSS");
            }

            var xml = await HttpReadHelper.ReadBoundedStringAsync(resp, MaxRssBytes, timeoutCts.Token);
            var parsed = ParseRssXmlSafely(xml, DateTime.UtcNow);
            if (parsed.Count == 0)
            {
                return (BuildFallbackAlerts(DateTime.UtcNow, isLiveFeed: false), "RSS rỗng, giữ tín hiệu dự phòng");
            }

            return (parsed, $"Google News VN RSS Live ({parsed.Count} tin mới)");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không thể kết nối Google News VN RSS, dùng tín hiệu thị trường dự phòng.");
            return (BuildFallbackAlerts(DateTime.UtcNow, isLiveFeed: false), "Ngoại tuyến - dùng tín hiệu thị trường dự phòng");
        }
    }

    public static List<MarketTrendAlert> ParseRssXmlSafely(string xmlContent, DateTime nowUtc)
    {
        return ParseRssEntriesSafely(xmlContent, 12, nowUtc)
            .Select(e =>
            {
                var (cat, impact, hint) = ClassifyTrendHeadline(e.Title);
                return new MarketTrendAlert
                {
                    Title = e.Title,
                    SourceName = e.Source,
                    ArticleUrl = e.Url,
                    SignalCategory = cat,
                    ImpactLevel = impact,
                    ActionHint = hint,
                    IsLiveFeed = true,
                    PublishedAtUtc = e.PublishedAtUtc,
                    FetchedAtUtc = nowUtc
                };
            })
            .ToList();
    }

    private static List<(string Title, string Source, string Url, DateTime PublishedAtUtc)> ParseRssEntriesSafely(
        string xmlContent,
        int maxItems,
        DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(xmlContent)) return new();

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            MaxCharactersFromEntities = 1024,
            MaxCharactersInDocument = MaxRssBytes
        };

        using var sr = new StringReader(xmlContent);
        using var xr = XmlReader.Create(sr, settings);
        var doc = XDocument.Load(xr, LoadOptions.None);

        var items = doc.Descendants("item").Take(maxItems).ToList();
        var results = new List<(string, string, string, DateTime)>(items.Count);

        foreach (var item in items)
        {
            var rawTitle = (item.Element("title")?.Value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(rawTitle)) continue;

            var link = (item.Element("link")?.Value ?? string.Empty).Trim();
            if (!UrlSafetyValidator.IsValidHttpOrHttpsUri(link, out _))
            {
                link = "https://news.google.com";
            }

            var source = (item.Element("source")?.Value ?? "Google News VN").Trim();
            if (string.IsNullOrWhiteSpace(source)) source = "Google News VN";

            var pubRaw = item.Element("pubDate")?.Value;
            var pubUtc = DateTimeOffset.TryParse(pubRaw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto)
                ? dto.UtcDateTime
                : nowUtc;

            results.Add((Truncate(rawTitle, 300), Truncate(source, 120), Truncate(link, 600), pubUtc));
        }

        return results;
    }

    private static (string Category, string Impact, string Hint) ClassifyTrendHeadline(string title)
    {
        var lower = title.ToLowerInvariant();
        if (lower.Contains("1688") || lower.Contains("trung quốc") || lower.Contains("nhập khẩu") || lower.Contains("cửa khẩu") || lower.Contains("c/o"))
        {
            return ("Nhập hàng 1688 & Hải quan", "Cao", "Cập nhật tỷ giá CNY/VND và kiểm tra thời gian thông quan cửa khẩu.");
        }
        if (lower.Contains("thuế") || lower.Contains("hóa đơn") || lower.Contains("nghị định") || lower.Contains("hải quan"))
        {
            return ("Thuế & Pháp lý TMĐT", "Cao", "Rà soát kê khai NĐ 117/2025, HĐĐT NĐ 70/2025 & chứng từ C/O Form E.");
        }
        if (lower.Contains("tiktok") || lower.Contains("livestream") || lower.Contains("koc") || lower.Contains("affiliate"))
        {
            return ("TikTok Shop & KOC", "Cao", "Tối ưu kịch bản 9:16 và đẩy tỷ lệ chuyển đổi qua KOC Affiliate.");
        }
        if (lower.Contains("shopee") || lower.Contains("phí sàn") || lower.Contains("lazada"))
        {
            return ("Shopee & Sàn TMĐT", "Trung bình", "Kiểm tra lại biên ròng SKU khi sàn điều chỉnh phí cố định / voucher.");
        }
        if (lower.Contains("cod") || lower.Contains("vận chuyển") || lower.Contains("giao hàng") || lower.Contains("logistics"))
        {
            return ("Logistics & COD", "Trung bình", "Bật xác nhận ZNS & ưu đãi VietQR cho đơn COD có điểm rủi ro > 60.");
        }
        return ("Thị trường TMĐT VN", "Trung bình", "Theo dõi nhu cầu ngành hàng và thử nghiệm mẫu 14 ngày trước khi gom lô.");
    }

    public static List<MarketTrendAlert> BuildFallbackAlerts(DateTime nowUtc, bool isLiveFeed = false) => new()
    {
        new()
        {
            Title = "TikTok Shop VN đẩy mạnh lưu lượng video ngắn review thật & Live gia dụng thông minh",
            SourceName = "Bản tin Thị trường DropshipOpsVN",
            ArticleUrl = "https://news.google.com/search?q=TikTok+Shop+Viet+Nam",
            SignalCategory = "TikTok Shop & KOC",
            ImpactLevel = "Cao",
            ActionHint = "Ưu tiên SKU nhẹ < 0.5kg có hệ số giá >= 2.2x để chạy video 9:16 & KOC Affiliate.",
            IsLiveFeed = isLiveFeed,
            PublishedAtUtc = nowUtc.AddHours(-2),
            FetchedAtUtc = nowUtc
        },
        new()
        {
            Title = "Áp dụng NĐ 117/2025 & NĐ 70/2025: Sàn TMĐT khấu trừ thuế tại nguồn & HĐĐT máy tính tiền",
            SourceName = "Bản tin Pháp lý TMĐT VN",
            ArticleUrl = "https://news.google.com/search?q=Nghi+dinh+117+2025+thuong+mai+dien+tu",
            SignalCategory = "Thuế & Pháp lý TMĐT",
            ImpactLevel = "Cao",
            ActionHint = "Tách riêng doanh thu bán hàng (1.5%) và hoa hồng Affiliate KOC (7%), kiểm tra so sánh 7 chế độ thuế.",
            IsLiveFeed = isLiveFeed,
            PublishedAtUtc = nowUtc.AddHours(-6),
            FetchedAtUtc = nowUtc
        },
        new()
        {
            Title = "Thông quan C/O Form E qua cửa khẩu Hữu Nghị giữ thuế nhập khẩu 0% cho hàng 1688 chính ngạch",
            SourceName = "Bản tin Hải quan TQ-VN",
            ArticleUrl = "https://news.google.com/search?q=nhap+hang+1688+chinh+ngach+CO+Form+E",
            SignalCategory = "Nhập hàng 1688 & Hải quan",
            ImpactLevel = "Cao",
            ActionHint = "Yêu cầu xưởng Đầu Trâu xuất đủ Invoice, Packing List & C/O Form E khi gom lô > 500kg.",
            IsLiveFeed = isLiveFeed,
            PublishedAtUtc = nowUtc.AddHours(-12),
            FetchedAtUtc = nowUtc
        },
        new()
        {
            Title = "Chi phí hoàn đơn COD trung bình 28.000đ/đơn + Ads trôi: Giải pháp xác nhận ZNS & đổi VietQR",
            SourceName = "Bản tin Logistics & COD",
            ArticleUrl = "https://news.google.com/search?q=chong+bom+hang+COD+Shopee+TikTok",
            SignalCategory = "Logistics & COD",
            ImpactLevel = "Trung bình",
            ActionHint = "Kích hoạt rule tự động gửi ZNS + tặng voucher 15k đổi VietQR khi điểm rủi ro COD > 60.",
            IsLiveFeed = isLiveFeed,
            PublishedAtUtc = nowUtc.AddHours(-18),
            FetchedAtUtc = nowUtc
        },
        new()
        {
            Title = "Shopee VN tăng ưu tiên tìm kiếm cho shop dán đủ nhãn phụ NĐ 43 & tem QR chống hàng giả",
            SourceName = "Bản tin Sàn TMĐT VN",
            ArticleUrl = "https://news.google.com/search?q=Shopee+Viet+Nam+tem+nhan+phu",
            SignalCategory = "Shopee & Sàn TMĐT",
            ImpactLevel = "Trung bình",
            ActionHint = "In sẵn nhãn phụ tiếng Việt NĐ 43/2017 + QR MiniStamp cho toàn bộ lô hàng nhập kho.",
            IsLiveFeed = isLiveFeed,
            PublishedAtUtc = nowUtc.AddHours(-24),
            FetchedAtUtc = nowUtc
        }
    };

    private static (
        List<SupplierOfferEvaluatedDto> Winners,
        List<SupplierOfferEvaluatedDto> Traps,
        decimal AvgWinnerMargin,
        List<ScannerTopMoverDto> TopMovers) AnalyzeCatalog(List<SupplierOfferEvaluatedDto> evaluated)
    {
        var winners = evaluated.Where(x => x.Verdict == "NÊN LÀM").ToList();
        var traps = evaluated.Where(x => x.Verdict == "LOẠI").ToList();
        var avgWinnerMargin = winners.Count > 0
            ? Math.Round(winners.Average(x => x.NetMarginPct), 1, MidpointRounding.AwayFromZero)
            : 0m;

        var topMarginWinners = winners
            .OrderByDescending(x => x.NetMarginPct)
            .ThenByDescending(x => x.NetProfitVnd)
            .Take(5)
            .Select(x => ToMover(x, "Biên cao nhất"));

        var cheapestWinners = winners
            .OrderBy(x => x.ActiveLandedCostVnd)
            .ThenByDescending(x => x.NetMarginPct)
            .Take(3)
            .Select(x => ToMover(x, "Vốn nhập thấp"));

        var redAlerts = traps
            .Where(x => x.IsRedOceanTrap)
            .OrderBy(x => x.NetMarginPct)
            .Take(2)
            .Select(x => ToMover(x, "Cảnh báo bẫy đỏ"));

        var movers = topMarginWinners
            .Concat(cheapestWinners)
            .Concat(redAlerts)
            .GroupBy(x => x.SkuCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Take(10)
            .ToList();

        return (winners, traps, avgWinnerMargin, movers);
    }

    private static ScannerTopMoverDto ToMover(SupplierOfferEvaluatedDto x, string tag) => new()
    {
        SkuCode = x.SkuCode,
        ProductName = x.ProductName,
        Category = x.Category,
        SourcePlatform = x.SourcePlatform,
        ActiveLandedCostVnd = x.ActiveLandedCostVnd,
        TargetSalePriceVnd = x.TargetSalePriceVnd,
        NetProfitVnd = x.NetProfitVnd,
        NetMarginPct = x.NetMarginPct,
        PriceMultiple = x.PriceMultiple,
        Verdict = x.Verdict,
        Tag = tag
    };

    private static async Task<List<MarketTrendAlertDto>> LoadRecentAlertsAsync(AppDbContext db, CancellationToken ct)
    {
        var rows = await db.MarketTrendAlerts
            .AsNoTracking()
            .OrderByDescending(x => x.PublishedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(15)
            .ToListAsync(ct);

        return rows.Select(a => new MarketTrendAlertDto
        {
            Id = a.Id,
            Title = a.Title,
            SourceName = a.SourceName,
            ArticleUrl = a.ArticleUrl,
            SignalCategory = a.SignalCategory,
            ImpactLevel = a.ImpactLevel,
            ActionHint = a.ActionHint,
            IsLiveFeed = a.IsLiveFeed,
            PublishedAtUtc = a.PublishedAtUtc,
            FetchedAtUtc = a.FetchedAtUtc
        }).ToList();
    }

    private static async Task<List<MarketScanLogDto>> LoadRecentLogsAsync(AppDbContext db, CancellationToken ct)
    {
        var rows = await db.MarketScanLogs
            .AsNoTracking()
            .OrderByDescending(x => x.ScannedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(10)
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            List<ScannerTopMoverDto> highlights;
            try
            {
                highlights = JsonSerializer.Deserialize<List<ScannerTopMoverDto>>(r.HighlightsJson) ?? new();
            }
            catch
            {
                highlights = new();
            }

            return new MarketScanLogDto
            {
                Id = r.Id,
                TriggerSource = r.TriggerSource,
                CnyRateUsed = r.CnyRateUsed,
                UsdRateUsed = r.UsdRateUsed,
                TotalSkusScanned = r.TotalSkusScanned,
                WinnerCount = r.WinnerCount,
                TrapCount = r.TrapCount,
                TrendSignalsFound = r.TrendSignalsFound,
                AvgWinnerMarginPct = r.AvgWinnerMarginPct,
                TopOpportunitySku = r.TopOpportunitySku,
                TopOpportunitySummary = r.TopOpportunitySummary,
                Highlights = highlights,
                Status = r.Status,
                DurationMs = r.DurationMs,
                ScannedAtUtc = r.ScannedAtUtc
            };
        }).ToList();
    }

    private static string Truncate(string val, int max) => val.Length <= max ? val : val[..max];
}
