using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VinaCore.Core.Consent;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Wave 5 APIs: Onboarding 3 phút Public, RBAC 6 vai trò &amp; Audit Log, If-Then Automation Rules &amp; Exception Inbox.
/// </summary>
[ApiController]
[Route("api/v1/workspace")]
public class WorkspaceOpsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly DatabaseReadyState _readyState;
    private readonly VinaConsentStore _consentStore;

    public WorkspaceOpsController(AppDbContext db, DatabaseReadyState readyState, VinaConsentStore consentStore)
    {
        _db = db;
        _readyState = readyState;
        _consentStore = consentStore;
    }

    [HttpGet("onboarding")]
    public async Task<IActionResult> GetOnboarding(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        var item = await _db.WorkspaceOnboardings.AsNoTracking().FirstOrDefaultAsync(ct)
            ?? new WorkspaceOnboarding();
        return Ok(item);
    }

    [Authorize]
    [HttpPost("onboarding")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> SaveOnboarding([FromBody] SaveOnboardingRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        if (!req.ConsentProfileAndLogin)
        {
            return BadRequest(new
            {
                error = "CONSENT_TIER1_REQUIRED",
                message = VinaConsentValidator.RequiredErrorMessage
            });
        }

        var now = DateTime.UtcNow;
        var item = await _db.WorkspaceOnboardings.FirstOrDefaultAsync(ct);
        if (item == null)
        {
            item = new WorkspaceOnboarding { WorkspaceCode = "PUBLIC-SANDBOX-01" };
            _db.WorkspaceOnboardings.Add(item);
        }

        item.ShopName = string.IsNullOrWhiteSpace(req.ShopName) ? item.ShopName : req.ShopName.Trim();
        item.EntityType = string.IsNullOrWhiteSpace(req.EntityType) ? item.EntityType : req.EntityType.Trim();
        item.TaxRegime2026 = string.IsNullOrWhiteSpace(req.TaxRegime2026) ? item.TaxRegime2026 : req.TaxRegime2026.Trim();
        item.TaxCode = req.TaxCode?.Trim() ?? string.Empty;
        item.InvoiceSeries = string.IsNullOrWhiteSpace(req.InvoiceSeries) ? "1C26TYY" : req.InvoiceSeries.Trim().ToUpperInvariant();
        item.DefaultWarehouse = string.IsNullOrWhiteSpace(req.DefaultWarehouse) ? "Kho Thủ Đức HCM" : req.DefaultWarehouse.Trim();
        item.ActiveChannelsCsv = string.IsNullOrWhiteSpace(req.ActiveChannelsCsv) ? "TikTok Shop,Shopee" : req.ActiveChannelsCsv.Trim();
        item.DefaultCarrier = string.IsNullOrWhiteSpace(req.DefaultCarrier) ? "SPX Express" : req.DefaultCarrier.Trim();
        item.StarterPack = string.IsNullOrWhiteSpace(req.StarterPack) ? "Desk Setup & Gia dụng Thông minh" : req.StarterPack.Trim();
        item.OnboardingCompleted = true;
        item.UpdatedAtUtc = now;

        var ownerEmail = string.IsNullOrWhiteSpace(req.OwnerEmail)
            ? $"{item.WorkspaceCode.ToLowerInvariant()}@dropshipopsvn.local"
            : req.OwnerEmail.Trim().ToLowerInvariant();
        var ownerName = string.IsNullOrWhiteSpace(req.OwnerFullName) ? item.ShopName : req.OwnerFullName.Trim();
        var ip = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim()
                 ?? HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = HttpContext.Request.Headers.UserAgent.ToString();

        var consentRecord = await _consentStore.AcceptAsync(
            new AcceptConsentRequest(
                // Đồng thuận ghi cho chính người đang đăng nhập, không cho email tự khai.
                UserId: User.FindFirst("sub")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? ownerEmail,
                Email: User.FindFirst("email")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? ownerEmail,
                FullName: ownerName,
                Phone: req.OwnerPhone,
                Role: string.IsNullOrWhiteSpace(req.Role) ? "OWNER" : req.Role.Trim(),
                SystemCode: "DropshipOpsVN",
                ConsentProfileAndLogin: req.ConsentProfileAndLogin,
                ConsentPreferencesAndAiHistory: req.ConsentPreferencesAndAiHistory,
                PolicyVersion: VinaConsentPolicy.Default.PolicyVersion),
            ip,
            ua,
            ct);

        _db.WorkspaceAuditLogs.Add(new WorkspaceAuditLog
        {
            ActorName = ownerName,
            RoleName = string.IsNullOrWhiteSpace(req.Role) ? "OWNER" : req.Role.Trim(),
            ActionType = "ONBOARDING_SAVED",
            EntityRef = item.WorkspaceCode,
            DetailSummary = $"Cập nhật pháp nhân {item.EntityType} · Thuế {item.TaxRegime2026} · NĐ 13/2023 Mức 1={(req.ConsentProfileAndLogin ? "OK" : "NO")}, Mức 2={(req.ConsentPreferencesAndAiHistory ? "OK" : "OFF")}",
            Severity = "INFO",
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);
        return Ok(new { onboarding = item, shopName = item.ShopName, entityType = item.EntityType, taxRegime2026 = item.TaxRegime2026, consent = consentRecord });
    }

    [Authorize]
    [HttpGet("payment-account")]
    public async Task<IActionResult> GetPaymentAccount(CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var cfg = await VietQrConfig.GetActiveAsync(_db, ct);
        return Ok(new { bankCode = cfg?.BankCode ?? "", accountNumber = cfg?.AccountNumber ?? "", accountName = cfg?.AccountName ?? "" });
    }

    [Authorize]
    [HttpPut("payment-account")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> SavePaymentAccount([FromBody] SavePaymentAccountRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var bank = (req.BankCode ?? "").Trim().ToUpperInvariant();
        var number = (req.AccountNumber ?? "").Replace(" ", "");
        var name = (req.AccountName ?? "").Trim();
        if (bank.Length is < 2 or > 20 || number.Length is < 6 or > 24 || !number.All(char.IsAsciiLetterOrDigit) || name.Length is 0 or > 120)
        {
            return BadRequest(new { message = "Cần đủ mã ngân hàng, số tài khoản (6 đến 24 ký tự chữ và số) và tên chủ tài khoản." });
        }

        var cfg = await _db.OrgPaymentSettings.Where(x => x.IsActive).OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (cfg == null) _db.OrgPaymentSettings.Add(cfg = new OrgPaymentSetting());
        cfg.BankCode = bank;
        cfg.AccountNumber = number;
        cfg.AccountName = name;
        cfg.UpdatedAtUtc = DateTime.UtcNow;
        _db.WorkspaceAuditLogs.Add(new WorkspaceAuditLog
        {
            ActorName = User.FindFirst("email")?.Value ?? User.Identity?.Name ?? "Người dùng",
            RoleName = "Chủ Shop",
            ActionType = "PAYMENT_ACCOUNT_UPDATED",
            EntityRef = bank,
            DetailSummary = $"Đổi tài khoản nhận cọc sang {bank}, số cuối {number[^4..]}",
            Severity = "HIGH",
            CreatedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);
        return Ok(new { bankCode = bank, accountNumber = number, accountName = name });
    }

    [HttpGet("roles")]
    public async Task<IActionResult> GetRolesAndAudit(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        var members = await _db.ShopRoleMembers.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
        var auditLogs = await _db.WorkspaceAuditLogs.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(60).ToListAsync(ct);
        return Ok(new
        {
            standardRoles = new[]
            {
                new { roleCode = "OWNER", roleName = "Chủ Shop", defaultLimit = 500_000_000m, hideCost = false },
                new { roleCode = "SOURCING", roleName = "Mua hàng TQ", defaultLimit = 20_000_000m, hideCost = false },
                new { roleCode = "WAREHOUSE", roleName = "Kho & Đóng gói", defaultLimit = 500_000m, hideCost = true },
                new { roleCode = "CSKH", roleName = "CSKH/Chốt đơn", defaultLimit = 300_000m, hideCost = true },
                new { roleCode = "ACCOUNTANT", roleName = "Kế toán", defaultLimit = 50_000_000m, hideCost = false },
                new { roleCode = "MARKETING_KOC", roleName = "Marketing/KOC", defaultLimit = 2_000_000m, hideCost = true }
            },
            members,
            auditLogs
        });
    }

    [Authorize]
    [HttpPost("members")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpsertMember([FromBody] UpsertShopMemberRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var now = DateTime.UtcNow;
        var member = !string.IsNullOrWhiteSpace(req.MemberCode)
            ? await _db.ShopRoleMembers.FirstOrDefaultAsync(x => x.MemberCode == req.MemberCode.Trim().ToUpperInvariant(), ct)
            : null;

        if (member == null)
        {
            member = new ShopRoleMember
            {
                MemberCode = $"MEM-{now:mmss}-{Guid.NewGuid().ToString("N")[..2].ToUpperInvariant()}"
            };
            _db.ShopRoleMembers.Add(member);
        }

        member.FullName = req.FullName.Trim();
        member.RoleCode = req.RoleCode.Trim().ToUpperInvariant();
        member.RoleName = req.RoleName.Trim();
        member.ApprovalLimitVnd = req.ApprovalLimitVnd;
        member.HideFactoryCost = req.HideFactoryCost;
        member.AllowedModulesCsv = string.IsNullOrWhiteSpace(req.AllowedModulesCsv) ? "OMS,WMS" : req.AllowedModulesCsv.Trim();
        member.Status = string.IsNullOrWhiteSpace(req.Status) ? "Active" : req.Status.Trim();
        member.UpdatedAtUtc = now;

        _db.WorkspaceAuditLogs.Add(new WorkspaceAuditLog
        {
            ActorName = "Chủ Shop",
            RoleName = "Chủ Shop",
            ActionType = "RBAC_MEMBER_UPSERT",
            EntityRef = member.MemberCode,
            DetailSummary = $"Phân quyền {member.FullName} -> {member.RoleName} (Hạn mức {member.ApprovalLimitVnd:N0}đ, Ẩn giá vốn: {member.HideFactoryCost})",
            Severity = "HIGH",
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);
        return Ok(member);
    }

    [HttpGet("rules")]
    public async Task<IActionResult> GetRulesAndInbox(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        var rules = await _db.AutomationRules.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
        var inbox = await _db.ExceptionInboxItems.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
        return Ok(new
        {
            summary = new
            {
                totalRules = rules.Count,
                enabledRules = rules.Count(r => r.IsEnabled),
                openAlerts = inbox.Count(i => i.Status == "OPEN"),
                criticalAlerts = inbox.Count(i => i.Status == "OPEN" && i.Severity == "CRITICAL")
            },
            rules,
            inbox
        });
    }

    [Authorize]
    [HttpPost("rules")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateRule([FromBody] CreateAutomationRuleRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var now = DateTime.UtcNow;
        var rule = new AutomationRule
        {
            RuleCode = $"AUTO-CUS-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
            RuleName = req.RuleName.Trim(),
            TriggerEvent = req.TriggerEvent.Trim(),
            ConditionText = req.ConditionText.Trim(),
            ActionText = req.ActionText.Trim(),
            IsEnabled = true,
            RunCount = 0,
            LastRunSummary = "Sẵn sàng thực thi",
            LastRunAtUtc = now
        };
        _db.AutomationRules.Add(rule);
        await _db.SaveChangesAsync(ct);
        return StatusCode(201, rule);
    }

    [Authorize]
    [HttpPost("rules/{id:int}/toggle")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> ToggleRule(int id, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var rule = await _db.AutomationRules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (rule == null) return NotFound(new { message = $"Không tìm thấy Rule #{id}." });
        rule.IsEnabled = !rule.IsEnabled;
        await _db.SaveChangesAsync(ct);
        return Ok(rule);
    }

    [Authorize]
    [HttpPost("rules/{id:int}/run")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RunRule(int id, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var rule = await _db.AutomationRules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (rule == null) return NotFound(new { message = $"Không tìm thấy Rule #{id}." });

        var now = DateTime.UtcNow;
        var generated = new List<ExceptionInboxItem>();
        string summary;

        if (rule.RuleCode.Contains("COD") || rule.RuleCode.Contains("RESCUE"))
        {
            var risky = await _db.CodRescueTasks.AsNoTracking()
                .Where(t => t.OrderState == "HoldDeposit" || t.OrderState == "DeliveryRescue")
                .ToListAsync(ct);
            summary = $"Quét DB OMS: phát hiện {risky.Count} đơn cần cọc VietQR / giải cứu giao hàng.";
            foreach (var r in risky.Take(2))
            {
                var alertCode = $"EX-{rule.RuleCode}-{r.OrderCode}";
                generated.Add(new ExceptionInboxItem
                {
                    AlertCode = alertCode,
                    Category = "OMS",
                    Severity = r.OrderState == "DeliveryRescue" ? "CRITICAL" : "HIGH",
                    Title = $"[{rule.RuleCode}] Đơn {r.OrderCode} ({r.OrderState})",
                    Detail = r.FailureReason,
                    RelatedCode = r.OrderCode,
                    SuggestedAction = r.RescueAction,
                    Status = "OPEN",
                    CreatedAtUtc = now
                });
            }
        }
        else if (rule.RuleCode.Contains("MARGIN"))
        {
            var redListings = await _db.ChannelListings.AsNoTracking()
                .Where(l => l.GuardZone == "RED" || l.GuardZone == "YELLOW")
                .ToListAsync(ct);
            summary = $"Quét ChannelListings: phát hiện {redListings.Count} listing biên thấp (<15%).";
            foreach (var l in redListings.Take(2))
            {
                generated.Add(new ExceptionInboxItem
                {
                    AlertCode = $"EX-{rule.RuleCode}-{l.ListingCode}",
                    Category = "MARGIN",
                    Severity = l.GuardZone == "RED" ? "CRITICAL" : "HIGH",
                    Title = $"[{rule.RuleCode}] {l.SkuCode} ({l.ChannelName}) biên {l.ProjectedNetMarginPct:0.0}%",
                    Detail = $"Giá bán {l.SalePriceVnd:N0}đ · Vốn {l.LandedCostVnd:N0}đ · CPA {l.AdsCpaVnd:N0}đ",
                    RelatedCode = l.ListingCode,
                    SuggestedAction = "Áp Combo B2B cứu Bẫy Đỏ hoặc Tạm dừng Ads",
                    Status = "OPEN",
                    CreatedAtUtc = now
                });
            }
        }
        else if (rule.RuleCode.Contains("RECON"))
        {
            var mismatches = await _db.SettlementBatches.AsNoTracking()
                .Where(s => s.ReconcileStatus != "MATCHED")
                .ToListAsync(ct);
            summary = $"Quét Đối soát 3 bên: {mismatches.Count} phiên có lệch tiền / phạt cân nặng.";
            foreach (var m in mismatches.Take(2))
            {
                generated.Add(new ExceptionInboxItem
                {
                    AlertCode = $"EX-{rule.RuleCode}-{m.BatchCode}",
                    Category = "RECONCILE",
                    Severity = "HIGH",
                    Title = $"[{rule.RuleCode}] Lệch {m.BatchCode}: {m.DiscrepancyVnd:N0}đ ({m.ReconcileStatus})",
                    Detail = $"ĐVVC {m.ChannelOrCarrier} · Đơn {m.OrderCode}",
                    RelatedCode = m.BatchCode,
                    SuggestedAction = "Mở Carrier Dispute Ticket",
                    Status = "OPEN",
                    CreatedAtUtc = now
                });
            }
        }
        else
        {
            var draftInvoices = await _db.EInvoiceDocuments.AsNoTracking()
                .Where(e => e.Status == "DRAFT_READY" || e.XmlType == "TT78_04SS_ADJUST")
                .ToListAsync(ct);
            var lowBatches = await _db.PurchaseOrders.AsNoTracking().CountAsync(ct);
            summary = $"Quét hệ thống ({lowBatches} PO, {draftInvoices.Count} HĐĐT chờ xử lý): đã đồng bộ cảnh báo mới.";
            generated.Add(new ExceptionInboxItem
            {
                AlertCode = $"EX-{rule.RuleCode}-{now:yyMMdd}",
                Category = "TT78",
                Severity = "MEDIUM",
                Title = $"[{rule.RuleCode}] Thực thi thành công ({draftInvoices.Count} HĐĐT chờ duyệt)",
                Detail = summary,
                RelatedCode = rule.RuleCode,
                SuggestedAction = "Kiểm tra hàng đợi TT78 & 04/SS",
                Status = "OPEN",
                CreatedAtUtc = now
            });
        }

        // Chạy lại cùng một luật: vấn đề cũ được mở lại, không tạo trùng mã cảnh báo.
        var codes = generated.Select(x => x.AlertCode).ToList();
        var known = await _db.ExceptionInboxItems.Where(x => codes.Contains(x.AlertCode)).ToListAsync(ct);
        foreach (var old in known)
        {
            old.Status = "OPEN";
            old.CreatedAtUtc = now;
            generated.RemoveAll(x => x.AlertCode == old.AlertCode);
        }
        _db.ExceptionInboxItems.AddRange(generated);
        generated.AddRange(known);

        rule.RunCount += 1;
        rule.LastRunSummary = summary;
        rule.LastRunAtUtc = now;

        _db.WorkspaceAuditLogs.Add(new WorkspaceAuditLog
        {
            ActorName = "Automation Engine",
            RoleName = "Hệ thống",
            ActionType = "RULE_EXECUTED",
            EntityRef = rule.RuleCode,
            DetailSummary = $"{summary} (Sinh {generated.Count} cảnh báo Exception Inbox)",
            Severity = "INFO",
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);
        return Ok(new { rule, alertsGenerated = generated.Count, newAlerts = generated });
    }

    [Authorize]
    [HttpPost("inbox/{id:int}/resolve")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> ResolveInboxItem(int id, [FromBody] ResolveInboxRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var item = await _db.ExceptionInboxItems.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item == null) return NotFound(new { message = $"Không tìm thấy cảnh báo #{id}." });

        item.Status = string.IsNullOrWhiteSpace(req.Status) ? "RESOLVED" : req.Status.Trim().ToUpperInvariant();
        _db.WorkspaceAuditLogs.Add(new WorkspaceAuditLog
        {
            ActorName = "Vận hành Shop",
            RoleName = "OWNER",
            ActionType = "INBOX_RESOLVED",
            EntityRef = item.AlertCode,
            DetailSummary = $"Đánh dấu {item.Status}: {item.Title}",
            Severity = "INFO",
            CreatedAtUtc = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);
        return Ok(item);
    }
}

public sealed class SaveOnboardingRequest
{
    public string ShopName { get; set; } = string.Empty;
    public string EntityType { get; set; } = "Công ty TNHH";
    public string TaxRegime2026 { get; set; } = "CORP_SMALL_17";
    public string TaxCode { get; set; } = string.Empty;
    public string InvoiceSeries { get; set; } = "1C26TYY";
    public string DefaultWarehouse { get; set; } = "Kho Thủ Đức HCM";
    public string ActiveChannelsCsv { get; set; } = "TikTok Shop,Shopee";
    public string DefaultCarrier { get; set; } = "SPX Express";
    public string StarterPack { get; set; } = string.Empty;
    public string? OwnerFullName { get; set; }
    public string? OwnerEmail { get; set; }
    public string? OwnerPhone { get; set; }
    public string? Role { get; set; }
    public bool ConsentProfileAndLogin { get; set; }
    public bool ConsentPreferencesAndAiHistory { get; set; }
}

public sealed class SavePaymentAccountRequest
{
    public string? BankCode { get; set; }
    public string? AccountNumber { get; set; }
    public string? AccountName { get; set; }
}

public sealed class UpsertShopMemberRequest
{
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string RoleCode { get; set; } = "CSKH";
    public string RoleName { get; set; } = "CSKH/Chốt đơn";
    public decimal ApprovalLimitVnd { get; set; } = 300_000m;
    public bool HideFactoryCost { get; set; } = true;
    public string AllowedModulesCsv { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
}

public sealed class CreateAutomationRuleRequest
{
    public string RuleName { get; set; } = string.Empty;
    public string TriggerEvent { get; set; } = "OnOrderCreated";
    public string ConditionText { get; set; } = string.Empty;
    public string ActionText { get; set; } = string.Empty;
}

public sealed class ResolveInboxRequest
{
    public string Status { get; set; } = "RESOLVED";
}
