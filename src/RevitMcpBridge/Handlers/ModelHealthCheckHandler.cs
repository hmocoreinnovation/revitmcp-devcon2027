using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using RevitMcpContracts.Dtos;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RevitMcpBridge.Handlers;

/// <summary>
/// Standalone handler for the check_model_health MCP tool.
/// Audits model warnings, CAD imports vs. links, in-place families, unplaced rooms,
/// sheeted vs. unsheeted views, and 10-category Revit template (.rte) compliance,
/// then renders the Hermosillo / Core Innovation Executive HTML Dashboard.
/// </summary>
public static class ModelHealthCheckHandler
{
    public static CheckModelHealthResponse ExecuteCheckModelHealth(
        Document doc,
        CheckModelHealthRequest request)
    {
        var response = new CheckModelHealthResponse
        {
            DocumentTitle = doc.Title
        };

        try
        {
            // 1. Warnings analysis
            var warnings = doc.GetWarnings() ?? new List<FailureMessage>();
            response.TotalWarnings = warnings.Count;

            int maxGroups = request.MaxWarningGroups > 0 ? request.MaxWarningGroups : 15;
            response.TopWarningGroups = warnings
                .GroupBy(w => w.GetDescriptionText() ?? "Unspecified Warning")
                .OrderByDescending(g => g.Count())
                .Take(maxGroups)
                .Select(g => new WarningGroupDto
                {
                    Description = g.Key,
                    Count = g.Count(),
                    SampleElementIds = g.SelectMany(w => w.GetFailingElements())
                        .Select(id => (int)id.Value)
                        .Distinct()
                        .Take(10)
                        .ToList()
                })
                .ToList();

            // 2. In-Place Families
            var inPlaceIds = new FilteredElementCollector(doc)
                .OfClass(typeof(FamilyInstance))
                .Cast<FamilyInstance>()
                .Where(fi => fi.Symbol?.Family?.IsInPlace == true)
                .Select(fi => (int)fi.Id.Value)
                .ToList();
            response.InPlaceFamilyCount = inPlaceIds.Count;
            response.InPlaceFamilyIds = inPlaceIds.Take(25).ToList();

            // 3. Imported CAD vs Linked CAD
            var importInstances = new FilteredElementCollector(doc)
                .OfClass(typeof(ImportInstance))
                .Cast<ImportInstance>()
                .ToList();

            var importedCadIds = importInstances.Where(i => !i.IsLinked).Select(i => (int)i.Id.Value).ToList();
            response.ImportedCadCount = importedCadIds.Count;
            response.ImportedCadIds = importedCadIds.Take(25).ToList();
            response.LinkedCadCount = importInstances.Count(i => i.IsLinked);

            response.RevitLinkCount = new FilteredElementCollector(doc)
                .OfClass(typeof(RevitLinkInstance))
                .GetElementCount();

            // 4. Unplaced or Invalid Rooms (Area <= 0 or Location == null)
            var invalidRoomIds = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Rooms)
                .WhereElementIsNotElementType()
                .OfType<Room>()
                .Where(r => r.Location == null || r.Area <= 1e-6)
                .Select(r => (int)r.Id.Value)
                .ToList();
            response.UnplacedOrInvalidRoomCount = invalidRoomIds.Count;
            response.UnplacedOrInvalidRoomIds = invalidRoomIds.Take(25).ToList();

            // 5. Views & Sheets hygiene
            var allViews = new FilteredElementCollector(doc)
                .OfClass(typeof(View))
                .Cast<View>()
                .Where(v => !v.IsTemplate)
                .ToList();

            var sheets = allViews.OfType<ViewSheet>().ToList();
            response.TotalSheets = sheets.Count;

            var placedViewIds = new HashSet<long>(
                sheets.SelectMany(s => s.GetAllPlacedViews()).Select(id => id.Value));

            var printableModelViews = allViews
                .Where(v => v is not ViewSheet &&
                            v is not ViewSchedule &&
                            v.CanBePrinted &&
                            v.ViewType != ViewType.ProjectBrowser &&
                            v.ViewType != ViewType.SystemBrowser)
                .ToList();

            response.TotalViews = printableModelViews.Count;
            response.ViewsNotOnSheetsCount = printableModelViews.Count(v => !placedViewIds.Contains(v.Id.Value));

            // 6. Template Compliance Audit across all 10 categories:
            // Line Styles, Filled Regions, Text Notes, Dimensions, Tags, Levels, Grids, Project Parameters, Views, and Families
            TemplateBaselineAuditService.PopulateTemplateAudit(doc, request, response);

            // 7. Compute Health Score (0..100) & Actionable Recommendations
            int score = 100;
            if (response.TotalWarnings > 0)
            {
                score -= Math.Min(30, response.TotalWarnings / 5 + 2);
                response.Recommendations.Add($"Resolve {response.TotalWarnings} model warning(s), starting with '{response.TopWarningGroups.FirstOrDefault()?.Description}'.");
            }
            if (response.TotalOutOfTemplateTypes > 0)
            {
                int penalty = Math.Min(25, (int)Math.Round((100.0 - response.OverallTemplateCompliancePercent) * 0.35));
                score -= Math.Max(3, penalty);
                var topOffendingCats = response.TemplateAuditCategories
                    .Where(c => c.OutOfTemplateTypesCount > 0)
                    .OrderByDescending(c => c.OutOfTemplateTypesCount)
                    .Take(3)
                    .Select(c => $"{c.Category} ({c.OutOfTemplateTypesCount} non-template types, {c.OutOfTemplateElementsCount} instances)");
                response.Recommendations.Add($"Standardize or purge {response.TotalOutOfTemplateTypes} out-of-template/imported type(s) across {string.Join(", ", topOffendingCats)} against template '{response.DetectedTemplateName}'.");
            }
            if (response.ImportedCadCount > 0)
            {
                score -= Math.Min(20, response.ImportedCadCount * 5);
                response.Recommendations.Add($"Replace {response.ImportedCadCount} imported CAD instance(s) with Linked CAD to avoid model bloat.");
            }
            if (response.InPlaceFamilyCount > 0)
            {
                score -= Math.Min(15, response.InPlaceFamilyCount * 2);
                response.Recommendations.Add($"Convert {response.InPlaceFamilyCount} In-Place Family instance(s) to loadable families for better performance.");
            }
            if (response.UnplacedOrInvalidRoomCount > 0)
            {
                score -= Math.Min(15, response.UnplacedOrInvalidRoomCount * 3);
                response.Recommendations.Add($"Clean up {response.UnplacedOrInvalidRoomCount} unplaced or redundant Room(s) from schedules.");
            }
            if (response.TotalViews > 20 && response.ViewsNotOnSheetsCount > response.TotalViews * 0.7)
            {
                score -= 10;
                response.Recommendations.Add($"{response.ViewsNotOnSheetsCount} of {response.TotalViews} printable views are not placed on any sheet; consider purging unused working views.");
            }

            if (response.Recommendations.Count == 0)
            {
                response.Recommendations.Add("Model is clean with zero warnings, no imported CAD, and no unplaced rooms.");
            }

            response.HealthScore = Math.Max(0, score);
            response.HealthGrade = response.HealthScore switch
            {
                >= 90 => "Excellent",
                >= 75 => "Good",
                >= 55 => "Fair",
                _ => "Needs Attention"
            };

            // 8. Generate Graphical HTML Executive Dashboard (and optionally open in default browser)
            response.HtmlReportPath = ModelHealthHtmlReportGenerator.GenerateAndOptionallyOpen(response, request);

            response.Ok = true;
            return response;
        }
        catch (Exception ex)
        {
            response.Ok = false;
            response.Error = ex.Message;
            return response;
        }
    }
}
