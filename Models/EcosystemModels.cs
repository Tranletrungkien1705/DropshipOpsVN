namespace DropshipOpsVN.Models;

/// <summary>Nhóm lĩnh vực trong Hệ sinh thái 35 ứng dụng.</summary>
public class EcosystemDomainSummaryDto
{
    public string Key { get; set; } = string.Empty;
    public string Id => Key;
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int AppCount { get; set; }
    public int Count => AppCount;
}

/// <summary>Thông tin một ứng dụng thành viên đã xác minh trong hệ sinh thái.</summary>
public class EcosystemAppDto
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string DomainLabel { get; set; } = string.Empty;
    public string RoleSummary { get; set; } = string.Empty;
    public string LiveUrl { get; set; } = string.Empty;
    public string HealthPath { get; set; } = "/healthz";
    public bool SupportsDirectSync { get; set; }
    public bool IsInternalOnly { get; set; }
}

/// <summary>Một bước trong chuỗi liên thông ứng dụng của Business Case.</summary>
public class BusinessCaseStepDto
{
    public int StepOrder { get; set; }
    public string AppKey { get; set; } = string.Empty;
    public string AppName { get; set; } = string.Empty;
    public string RoleInCase { get; set; } = string.Empty;
    public string LiveUrl { get; set; } = string.Empty;
    public string ActionHint { get; set; } = string.Empty;
}

/// <summary>Kịch bản nghiệp vụ đầu-cuối (End-to-End Business Case) liên thông đa ứng dụng.</summary>
public class BusinessCaseDto
{
    public string CaseCode { get; set; } = string.Empty;
    public string Pillar { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Trigger { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Message => Summary;
    public string LegalAndTaxRule { get; set; } = string.Empty;
    public string AccountingNote { get; set; } = string.Empty;
    public List<string> RelatedPlaybookCodes { get; set; } = new();
    public List<BusinessCaseStepDto> AppChain { get; set; } = new();
}

/// <summary>Bản đồ kiến trúc hệ sinh thái 35 ứng dụng &amp; 14 kịch bản nghiệp vụ đầu-cuối.</summary>
public class EcosystemBlueprintResponse
{
    public int TotalApps { get; set; }
    public int TotalCases { get; set; }
    public List<EcosystemDomainSummaryDto> Domains { get; set; } = new();
    public List<EcosystemAppDto> Apps { get; set; } = new();
    public List<BusinessCaseDto> BusinessCases { get; set; } = new();
}
