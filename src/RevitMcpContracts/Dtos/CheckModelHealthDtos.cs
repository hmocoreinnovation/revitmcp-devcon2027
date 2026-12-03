using System.Collections.Generic;

namespace RevitMcpContracts.Dtos;

/// <summary>
/// Request payload for the check_model_health MCP tool.
/// </summary>
public sealed class CheckModelHealthRequest
{
    public int MaxWarningGroups { get; set; } = 15;
    public string? TemplatePath { get; set; }
    public string TemplatePrefix { get; set; } = "HMO_";
    public bool ForceReloadTemplateBaseline { get; set; } = false;
    public int MaxOutOfTemplateItemsPerCategory { get; set; } = 25;
    public bool GenerateHtmlReport { get; set; } = true;
    public bool OpenHtmlInBrowser { get; set; } = true;
    public string? HtmlOutputPath { get; set; }
}

/// <summary>
/// Structured BIM health and template-compliance response returned to the MCP client
/// and rendered into the Hermosillo / Core Innovation Executive HTML Dashboard.
/// </summary>
public sealed class CheckModelHealthResponse
{
    public bool Ok { get; set; }
    public string? DocumentTitle { get; set; }
    public int HealthScore { get; set; }
    public string HealthGrade { get; set; } = "Good"; // "Excellent", "Good", "Fair", "Needs Attention"
    public string? HtmlReportPath { get; set; }

    // Template Identification & Compliance Summary
    public string? DetectedTemplateName { get; set; }
    public string? DetectedTemplatePath { get; set; }
    public string? TemplateComparisonMode { get; set; }
    public double OverallTemplateCompliancePercent { get; set; }
    public int TotalOutOfTemplateTypes { get; set; }
    public int TotalOutOfTemplateInstances { get; set; }
    public List<TemplateCategoryAuditDto> TemplateAuditCategories { get; set; } = new();

    // General Model Health Metrics
    public int TotalWarnings { get; set; }
    public int InPlaceFamilyCount { get; set; }
    public List<int> InPlaceFamilyIds { get; set; } = new();
    public int ImportedCadCount { get; set; }
    public List<int> ImportedCadIds { get; set; } = new();
    public int LinkedCadCount { get; set; }
    public int RevitLinkCount { get; set; }
    public int UnplacedOrInvalidRoomCount { get; set; }
    public List<int> UnplacedOrInvalidRoomIds { get; set; } = new();
    public int TotalViews { get; set; }
    public int ViewsNotOnSheetsCount { get; set; }
    public int TotalSheets { get; set; }
    public List<WarningGroupDto> TopWarningGroups { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public string? Error { get; set; }
}

public sealed class TemplateCategoryAuditDto
{
    public string Category { get; set; } = string.Empty;
    public int TotalTypesCount { get; set; }
    public int TotalElementsCount { get; set; }
    public int InTemplateTypesCount { get; set; }
    public int InTemplateElementsCount { get; set; }
    public int OutOfTemplateTypesCount { get; set; }
    public int OutOfTemplateElementsCount { get; set; }
    public List<OutOfTemplateTypeItemDto> OutOfTemplateTypes { get; set; } = new();
    public bool Truncated { get; set; }
}

public sealed class OutOfTemplateTypeItemDto
{
    public int? TypeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? SubCategoryOrFamily { get; set; }
    public int InstanceCount { get; set; }
    public string Reason { get; set; } = "Not present in template baseline";
}

public sealed class WarningGroupDto
{
    public string Description { get; set; } = string.Empty;
    public int Count { get; set; }
    public List<int> SampleElementIds { get; set; } = new();
}
