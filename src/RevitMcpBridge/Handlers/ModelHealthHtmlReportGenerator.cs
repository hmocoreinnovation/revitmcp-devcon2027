using RevitMcpContracts.Dtos;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace RevitMcpBridge.Handlers;

internal static class ModelHealthHtmlReportGenerator
{
    private static readonly string[] CategoryColors =
    {
        "#E55927", // Hermosillo Orange
        "#1E293B", // Deep Slate Navy
        "#0D9488", // Teal
        "#4F46E5", // Indigo
        "#0EA5E9", // Sky Blue
        "#10B981", // Emerald
        "#F59E0B", // Amber
        "#8B5CF6", // Violet
        "#EC4899", // Pink
        "#3B82F6", // Blue
        "#14B8A6", // Cyan-Teal
        "#6366F1", // Royal Indigo
        "#F97316", // Bright Orange
        "#64748B"  // Slate
    };

    public static string? GenerateAndOptionallyOpen(
        CheckModelHealthResponse data,
        CheckModelHealthRequest request)
    {
        if (!request.GenerateHtmlReport)
            return null;

        try
        {
            string outputPath = request.HtmlOutputPath ?? string.Empty;
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                string docsDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string exportDir = Path.Combine(docsDir, "RevitMcpExports");
                Directory.CreateDirectory(exportDir);

                string rawTitle = string.IsNullOrWhiteSpace(data.DocumentTitle) ? "RevitProject" : data.DocumentTitle!;
                string safeTitle = string.Join("_", rawTitle.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
                if (string.IsNullOrWhiteSpace(safeTitle)) safeTitle = "RevitProject";

                outputPath = Path.Combine(exportDir, $"ModelHealth_{safeTitle}.html");
            }
            else
            {
                string? dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
            }

            string html = BuildHtmlDocument(data);
            File.WriteAllText(outputPath, html, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            if (request.OpenHtmlInBrowser)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(outputPath)
                    {
                        UseShellExecute = true
                    });
                }
                catch { }
            }

            return outputPath;
        }
        catch
        {
            return null;
        }
    }

    private static string LoadEmbeddedPngDataUri(string resourceShortName)
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string fullName = $"RevitMcpBridge.Resources.{resourceShortName}";
            using Stream? s = asm.GetManifestResourceStream(fullName);
            if (s == null) return string.Empty;

            using var ms = new MemoryStream();
            s.CopyTo(ms);
            string b64 = Convert.ToBase64String(ms.ToArray());
            return $"data:image/png;base64,{b64}";
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string BuildHtmlDocument(CheckModelHealthResponse d)
    {
        string docTitle = H(string.IsNullOrWhiteSpace(d.DocumentTitle) ? "Active Revit Model" : d.DocumentTitle!);
        string tplName = H(string.IsNullOrWhiteSpace(d.DetectedTemplateName) ? "HMO_Template_Default" : d.DetectedTemplateName!);
        string tplMode = H(string.IsNullOrWhiteSpace(d.TemplateComparisonMode) ? "TemplateBaseline" : d.TemplateComparisonMode!);
        string dateStr = DateTime.Now.ToString("dd MMM yyyy · HH:mm", CultureInfo.InvariantCulture);

        string logoHLightUri = LoadEmbeddedPngDataUri("logo_h_light.png");
        string logoHDarkUri = LoadEmbeddedPngDataUri("logo_h_dark.png");
        string logoCoreLightUri = LoadEmbeddedPngDataUri("logo_core_light.png");
        string logoCoreDarkUri = LoadEmbeddedPngDataUri("logo_core_dark.png");

        int numAuditedCategories = d.TemplateAuditCategories.Count;
        int totalTypes = d.TemplateAuditCategories.Sum(c => c.TotalTypesCount);
        int totalElements = d.TemplateAuditCategories.Sum(c => c.TotalElementsCount);
        int inTplTypes = d.TemplateAuditCategories.Sum(c => c.InTemplateTypesCount);
        int inTplElements = d.TemplateAuditCategories.Sum(c => c.InTemplateElementsCount);

        var bestCategory = d.TemplateAuditCategories
            .OrderByDescending(c => c.TotalTypesCount > 0 ? (double)c.InTemplateTypesCount / c.TotalTypesCount : 1.0)
            .ThenByDescending(c => c.TotalElementsCount)
            .FirstOrDefault();

        var topOffenderCategory = d.TemplateAuditCategories
            .OrderByDescending(c => c.OutOfTemplateTypesCount)
            .ThenByDescending(c => c.OutOfTemplateElementsCount)
            .FirstOrDefault();

        string bestCatName = H(bestCategory?.Category ?? "Levels & Grids");
        double bestCatPct = bestCategory != null && bestCategory.TotalTypesCount > 0
            ? Math.Round((double)bestCategory.InTemplateTypesCount / bestCategory.TotalTypesCount * 100.0, 0)
            : 100.0;
        string bestCatSub = bestCategory != null
            ? $"{bestCategory.InTemplateTypesCount} of {bestCategory.TotalTypesCount} official types · {bestCategory.TotalElementsCount} placed elements"
            : "100% template alignment";

        string offenderCatName = H(topOffenderCategory != null && topOffenderCategory.OutOfTemplateTypesCount > 0
            ? topOffenderCategory.Category
            : "Zero Out-of-Template Categories");
        int offenderTypesCount = topOffenderCategory?.OutOfTemplateTypesCount ?? 0;
        string offenderSub = topOffenderCategory != null && topOffenderCategory.OutOfTemplateTypesCount > 0
            ? $"{topOffenderCategory.OutOfTemplateElementsCount} placed instances using non-template types in {topOffenderCategory.Category}"
            : "All audited categories match the official template baseline";

        double circ = 326.73;
        double scoreClamp = Math.Max(0, Math.Min(100, d.HealthScore));
        double dashOffset = circ * (1.0 - scoreClamp / 100.0);
        string ringColor = d.HealthScore >= 85 ? "#0D9488" : (d.HealthScore >= 65 ? "#E55927" : "#E11D48");

        // Build Category Horizontal Bars (Sheet 1)
        var barsSb = new StringBuilder();
        for (int i = 0; i < d.TemplateAuditCategories.Count; i++)
        {
            var cat = d.TemplateAuditCategories[i];
            string color = CategoryColors[i % CategoryColors.Length];
            double compliancePct = cat.TotalTypesCount > 0
                ? Math.Round((double)cat.InTemplateTypesCount / cat.TotalTypesCount * 100.0, 0)
                : 100.0;

            string badgeHtml = cat.OutOfTemplateTypesCount == 0
                ? "<span class=\"cat-badge badge-ok\">100% TEMPLATE</span>"
                : $"<span class=\"cat-badge badge-warn\">{cat.OutOfTemplateTypesCount} OUT-OF-TEMPLATE</span>";

            barsSb.AppendLine($@"
            <div class=""module-row"" onclick=""filterByCategory('{H(cat.Category)}')"" title=""Click to inspect {H(cat.Category)} below"">
              <div class=""module-label"">
                <span class=""module-name"">{H(cat.Category)}</span>
                {badgeHtml}
              </div>
              <div class=""module-track-wrap"">
                <div class=""module-track"">
                  <div class=""module-fill"" style=""width:{Math.Max(2, compliancePct).ToString(CultureInfo.InvariantCulture)}%; background:{color};""></div>
                  <div class=""module-ref-tick"" style=""left:75%;"" title=""Corporate Compliance Target (75%)""></div>
                </div>
              </div>
              <div class=""module-stats"">
                <div class=""module-pct"" style=""color:{color};"">{compliancePct.ToString(CultureInfo.InvariantCulture)}%</div>
                <div class=""module-sub"">{cat.InTemplateTypesCount}/{cat.TotalTypesCount} types · {cat.TotalElementsCount} elems</div>
              </div>
            </div>");
        }

        // Build SVG Donut Chart & Right-side Category Distribution Bars (Sheet 2)
        var donutSb = new StringBuilder();
        var rightBarsSb = new StringBuilder();
        double donutCirc = 2 * Math.PI * 66.0;
        double cumulativeAngle = -90.0;
        int totalForDonut = Math.Max(1, d.TemplateAuditCategories.Sum(c => Math.Max(1, c.TotalTypesCount)));

        for (int i = 0; i < d.TemplateAuditCategories.Count; i++)
        {
            var cat = d.TemplateAuditCategories[i];
            string color = CategoryColors[i % CategoryColors.Length];
            int weight = Math.Max(1, cat.TotalTypesCount);
            double fraction = (double)weight / totalForDonut;
            double segLen = Math.Max(2.0, fraction * donutCirc - 3.0);
            double sweepDeg = fraction * 360.0;

            donutSb.AppendLine($@"
              <circle cx=""100"" cy=""100"" r=""66"" fill=""none"" stroke=""{color}"" stroke-width=""24""
                      stroke-dasharray=""{segLen.ToString("F2", CultureInfo.InvariantCulture)} {donutCirc.ToString("F2", CultureInfo.InvariantCulture)}""
                      transform=""rotate({cumulativeAngle.ToString("F2", CultureInfo.InvariantCulture)} 100 100)"" />");
            cumulativeAngle += sweepDeg;

            double sharePct = totalTypes > 0 ? Math.Round((double)cat.TotalTypesCount / totalTypes * 100.0, 0) : 0;
            rightBarsSb.AppendLine($@"
            <div class=""role-row"" onclick=""filterByCategory('{H(cat.Category)}')"">
              <div class=""role-name"">{H(cat.Category)}</div>
              <div class=""role-track-wrap"">
                <div class=""module-track"">
                  <div class=""module-fill"" style=""width:{Math.Max(3, sharePct).ToString(CultureInfo.InvariantCulture)}%; background:{color};""></div>
                  <div class=""module-ref-tick"" style=""left:15%;""></div>
                </div>
              </div>
              <div class=""role-stats"">
                <div class=""role-pct"">{sharePct}%</div>
                <div class=""role-sub"">{cat.TotalTypesCount} types · {cat.OutOfTemplateTypesCount} out</div>
              </div>
            </div>");
        }

        // Build Numbered Recommendations & Key Hygiene Subcards (01, 02, 03, 04 at bottom of Sheet 2)
        // Number + Category Indicator Tag on the top row, bold Title directly underneath it, and description below that.
        var recsSb = new StringBuilder();
        var hygieneCards = new List<(string Tag, string Title, string Desc)>
        {
            ($"REVIT WARNINGS · {d.TotalWarnings} ACTIVE",
             d.TotalWarnings == 0 ? "Zero Model Warnings" : (d.TopWarningGroups.FirstOrDefault()?.Description ?? "Model Warnings Detected"),
             d.TotalWarnings == 0
                 ? "No warnings detected in doc.GetWarnings()."
                 : $"{d.TotalWarnings} total warnings across {d.TopWarningGroups.Count} warning categories."),
            ($"CAD & LINKS HYGIENE · {d.ImportedCadCount} IMPORTED CAD",
             d.ImportedCadCount == 0 ? "Clean CAD Linking Strategy" : $"{d.ImportedCadCount} Imported CAD Instance(s) Detected",
             $"{d.LinkedCadCount} Linked CAD · {d.RevitLinkCount} Revit Links · {d.ImportedCadCount} Imported CAD (prefer Linked CAD)."),
            ($"FAMILIES & ROOMS · {d.InPlaceFamilyCount} IN-PLACE",
             $"{d.InPlaceFamilyCount} In-Place Families · {d.UnplacedOrInvalidRoomCount} Unplaced Rooms",
             "In-place families and unplaced/zero-area rooms should be minimized to keep file size and schedules clean."),
            ($"VIEWS & SHEETS · {d.TotalSheets} SHEETS",
             $"{d.ViewsNotOnSheetsCount} of {d.TotalViews} Printable Views Not on Sheets",
             d.Recommendations.FirstOrDefault() ?? "Review working views and purge unused views before publishing.")
        };

        for (int i = 0; i < hygieneCards.Count; i++)
        {
            var hc = hygieneCards[i];
            recsSb.AppendLine($@"
            <div class=""subcard-item"">
              <div class=""subcard-header-line"">
                <span class=""subcard-num"">0{i + 1}</span>
                <span class=""subcard-tag"">{H(hc.Tag)}</span>
              </div>
              <div class=""subcard-title"">{H(hc.Title)}</div>
              <div class=""subcard-desc"">{H(hc.Desc)}</div>
            </div>");
        }

        var flatOutItems = d.TemplateAuditCategories
            .SelectMany(c => c.OutOfTemplateTypes.Select(o => new
            {
                category = c.Category,
                typeId = o.TypeId,
                name = o.Name,
                family = o.SubCategoryOrFamily ?? "-",
                instances = o.InstanceCount,
                reason = o.Reason
            }))
            .ToList();

        string outItemsJson = JsonSerializer.Serialize(flatOutItems);

        return $@"<!DOCTYPE html>
<html lang=""en"">
<head>
  <meta charset=""UTF-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <title>Model Health & Template Audit — {docTitle}</title>
  <style>
    :root {{
      --font-body: 'Artifakt Element Book', 'Artifakt Element', Arial, Helvetica, sans-serif;
      --font-heading: 'Artifakt Element Black', 'Artifakt Element Heavy', 'Artifakt Element', Arial, Helvetica, sans-serif;
      --bg-page: #F3F5F8;
      --bg-card: #FFFFFF;
      --bg-subtle: #F8FAFC;
      --text-main: #0F172A;
      --text-secondary: #475569;
      --text-muted: #64748B;
      --border-color: #E2E8F0;
      --hmo-orange: #E55927;
      --hmo-orange-light: #FFF0E6;
      --hmo-navy: #1E293B;
      --hmo-teal: #0D9488;
      --track-bg: #EEF2F6;
      --icon-fg: #0F172A;
      --icon-bg: #F8FAFC;
      --icon-border: #CBD5E1;
    }}
    body.dark-mode {{
      --bg-page: #0B1120;
      --bg-card: #111827;
      --bg-subtle: #1E293B;
      --text-main: #F8FAFC;
      --text-secondary: #CBD5E1;
      --text-muted: #94A3B8;
      --border-color: #1E293B;
      --hmo-orange-light: rgba(229, 89, 39, 0.16);
      --hmo-navy: #38BDF8;
      --track-bg: #1E293B;
      --icon-fg: #F8FAFC;
      --icon-bg: #1E293B;
      --icon-border: #334155;
    }}
    * {{ box-sizing: border-box; margin: 0; padding: 0; }}
    body {{
      font-family: var(--font-body);
      background: var(--bg-page);
      color: var(--text-main);
      line-height: 1.45;
      padding-bottom: 48px;
      transition: background 0.2s, color 0.2s;
    }}
    /* Artifakt Element Black at normal 1.00 width for clean, uncrowded titles and subtitles */
    h1, h2, h3, .hero-title, .overline, .topbar-title, .module-name, .module-pct,
    .callout-title, .callout-metric, .role-name, .role-pct, .subcard-title, .subcard-num,
    .gauge-pct, .donut-total-svg, th {{
      font-family: var(--font-heading);
      font-weight: 800;
      font-stretch: 100%;
    }}

    /* Theme-aware Logos (Light vs Night Mode) */
    .logo-dark {{ display: none !important; }}
    .logo-light {{ display: inline-block !important; }}
    body.dark-mode .logo-light {{ display: none !important; }}
    body.dark-mode .logo-dark {{ display: inline-block !important; }}

    /* Top Navbar */
    .topbar {{
      background: var(--bg-card);
      border-bottom: 1px solid var(--border-color);
      padding: 12px 32px;
      display: flex;
      align-items: center;
      justify-content: space-between;
      position: sticky;
      top: 0;
      z-index: 50;
    }}
    .topbar-left {{
      display: flex;
      align-items: center;
      gap: 16px;
    }}
    .topbar-core-logo {{
      height: 30px;
      width: auto;
      display: block;
    }}
    .topbar-divider {{
      width: 1px;
      height: 22px;
      background: var(--border-color);
    }}
    .topbar-title {{
      font-size: 15.5px;
      font-weight: 800;
      color: var(--text-main);
    }}
    .topbar-actions {{
      display: flex;
      align-items: center;
      gap: 8px;
    }}

    /* Minimalist High-Contrast Silhouette Icon-Only Buttons */
    .icon-btn {{
      width: 38px;
      height: 38px;
      border-radius: 9px;
      border: 1px solid var(--icon-border);
      background: var(--icon-bg);
      color: var(--icon-fg);
      cursor: pointer;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      transition: all 0.15s ease;
    }}
    .icon-btn:hover {{
      border-color: var(--hmo-orange);
      color: var(--hmo-orange);
      transform: translateY(-1px);
    }}
    .icon-btn.primary {{
      background: var(--hmo-orange);
      border-color: var(--hmo-orange);
      color: #FFFFFF;
    }}
    .icon-btn.primary:hover {{
      background: #D04B1B;
      border-color: #D04B1B;
      color: #FFFFFF;
    }}
    .icon-btn svg {{
      width: 18px;
      height: 18px;
      fill: currentColor;
      display: block;
    }}
    .icon-sun {{ display: none; }}
    .icon-moon {{ display: block; }}
    body.dark-mode .icon-moon {{ display: none; }}
    body.dark-mode .icon-sun {{ display: block; }}

    /* Live Telemetry Subbar */
    .telemetry-bar {{
      background: var(--bg-subtle);
      border-bottom: 1px solid var(--border-color);
      padding: 8px 32px;
      font-size: 11.5px;
      color: var(--text-secondary);
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
    }}
    .pulse-dot {{
      width: 8px; height: 8px; border-radius: 50%;
      background: #10B981; display: inline-block; margin-right: 6px;
      box-shadow: 0 0 0 3px rgba(16, 185, 129, 0.2);
    }}
    .hl-orange {{ color: var(--hmo-orange); font-weight: 800; }}
    .hl-teal {{ color: var(--hmo-teal); font-weight: 800; }}
    .hl-navy {{ color: var(--text-main); font-weight: 800; }}

    /* Container & Executive Sheets */
    .container {{
      max-width: 1260px;
      margin: 26px auto;
      padding: 0 24px;
      display: flex;
      flex-direction: column;
      gap: 28px;
    }}
    .exec-card {{
      background: var(--bg-card);
      border: 1px solid var(--border-color);
      border-radius: 18px;
      padding: 36px 42px;
      box-shadow: 0 4px 20px rgba(15, 23, 42, 0.04);
    }}

    /* Sheet 1 Hero */
    .hero-grid {{
      display: grid;
      grid-template-columns: 1fr auto;
      gap: 32px;
      align-items: center;
      margin-bottom: 28px;
    }}
    .hero-brand-row {{
      display: flex;
      align-items: center;
      gap: 12px;
      margin-bottom: 8px;
    }}
    .hero-h-logo {{
      height: 28px;
      width: auto;
    }}
    .overline {{
      font-size: 11px;
      font-weight: 800;
      text-transform: uppercase;
      letter-spacing: 0.08em;
      color: var(--hmo-orange);
      margin-bottom: 4px;
    }}
    .hero-title {{
      font-size: 30px;
      font-weight: 800;
      color: var(--text-main);
      margin-bottom: 10px;
    }}
    .hero-meta {{
      display: flex;
      flex-wrap: wrap;
      gap: 18px;
      font-size: 13px;
      color: var(--text-secondary);
      margin-bottom: 14px;
    }}
    .hero-summary {{
      font-size: 14px;
      color: var(--text-secondary);
      max-width: 780px;
      line-height: 1.6;
    }}

    /* Right Gauge Ring */
    .gauge-box {{
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 10px;
    }}
    .gauge-pill {{
      font-size: 10.5px;
      font-weight: 800;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      padding: 4px 14px;
      border-radius: 999px;
      border: 1px solid var(--border-color);
      color: var(--text-secondary);
      background: var(--bg-subtle);
    }}

    /* Corporate Target Bar */
    .target-section {{
      border-top: 1px solid var(--border-color);
      border-bottom: 1px solid var(--border-color);
      padding: 20px 0;
      margin-bottom: 26px;
    }}
    .target-header {{
      display: flex;
      justify-content: space-between;
      align-items: center;
      font-size: 11px;
      font-weight: 800;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--text-secondary);
      margin-bottom: 10px;
    }}
    .target-track {{
      position: relative;
      height: 10px;
      background: var(--track-bg);
      border-radius: 999px;
      overflow: visible;
    }}
    .target-fill {{
      height: 100%;
      background: var(--hmo-navy);
      border-radius: 999px;
      transition: width 0.6s ease;
    }}
    .target-marker {{
      position: absolute;
      top: -5px;
      bottom: -5px;
      width: 2px;
      background: var(--hmo-navy);
    }}
    .target-foot {{
      font-size: 12px;
      color: var(--text-secondary);
      margin-top: 8px;
      font-weight: 700;
    }}

    /* Category Horizontal Matrix */
    .matrix-header {{
      display: flex;
      justify-content: space-between;
      align-items: center;
      margin-bottom: 16px;
    }}
    .matrix-title {{
      font-size: 11.5px;
      font-weight: 800;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--text-secondary);
    }}
    .matrix-legend {{
      font-size: 11.5px;
      color: var(--text-muted);
      display: flex;
      align-items: center;
      gap: 14px;
    }}
    .module-row {{
      display: grid;
      grid-template-columns: 270px 1fr 170px;
      align-items: center;
      gap: 20px;
      padding: 11px 8px;
      border-bottom: 1px solid var(--border-color);
      cursor: pointer;
      border-radius: 8px;
      transition: background 0.15s;
    }}
    .module-row:hover {{ background: var(--bg-subtle); }}
    .module-label {{ display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }}
    .module-name {{ font-size: 13.5px; font-weight: 800; color: var(--text-main); }}
    .cat-badge {{
      font-size: 9.5px;
      font-weight: 800;
      padding: 2px 6px;
      border-radius: 4px;
    }}
    .badge-ok {{ background: rgba(16, 185, 129, 0.12); color: #0D9488; }}
    .badge-warn {{ background: var(--hmo-orange-light); color: var(--hmo-orange); }}
    .module-track-wrap {{ padding: 0 8px; }}
    .module-track {{
      position: relative;
      height: 8px;
      background: var(--track-bg);
      border-radius: 999px;
    }}
    .module-fill {{
      height: 100%;
      border-radius: 999px;
    }}
    .module-ref-tick {{
      position: absolute;
      top: -6px;
      bottom: -6px;
      width: 1.5px;
      background: rgba(229, 89, 39, 0.55);
    }}
    .module-stats {{ text-align: right; }}
    .module-pct {{ font-size: 15px; font-weight: 800; line-height: 1.1; }}
    .module-sub {{ font-size: 11px; color: var(--text-muted); margin-top: 2px; }}

    /* Bottom 2 Callout Cards */
    .callout-grid {{
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 22px;
      margin-top: 28px;
    }}
    .callout-card {{
      border: 1.5px solid var(--border-color);
      border-radius: 14px;
      padding: 20px 24px;
      display: flex;
      justify-content: space-between;
      align-items: center;
    }}
    .callout-card.orange-tint {{
      border-color: #FDBA74;
      background: rgba(255, 247, 237, 0.55);
    }}
    body.dark-mode .callout-card.orange-tint {{
      border-color: rgba(229, 89, 39, 0.45);
      background: rgba(229, 89, 39, 0.08);
    }}
    .callout-tag {{
      font-size: 10.5px;
      font-weight: 800;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--text-muted);
      margin-bottom: 4px;
    }}
    .callout-card.orange-tint .callout-tag {{ color: var(--hmo-orange); }}
    .callout-title {{ font-size: 18px; font-weight: 800; color: var(--text-main); margin-bottom: 4px; }}
    .callout-sub {{ font-size: 12px; color: var(--text-secondary); }}
    .callout-metric {{ font-size: 22px; font-weight: 800; color: var(--text-main); white-space: nowrap; margin-left: 16px; }}
    .callout-card.orange-tint .callout-metric {{ color: var(--hmo-orange); }}

    .sheet-footer {{
      display: flex;
      justify-content: space-between;
      font-size: 11.5px;
      color: var(--text-muted);
      margin-top: 22px;
      padding-top: 14px;
      border-top: 1px solid var(--border-color);
    }}

    /* Sheet 2 Top Accent & Left-Justified Header (No Duplicate Logo) */
    .sheet2-top-border {{
      border-top: 4px solid #0F172A;
    }}
    body.dark-mode .sheet2-top-border {{
      border-top-color: var(--hmo-orange);
    }}
    .brand-header {{
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      text-align: left;
      padding-bottom: 20px;
      margin-bottom: 26px;
      border-bottom: 1px solid var(--border-color);
    }}
    .sheet2-title {{
      font-size: 18px;
      font-weight: 800;
      color: var(--text-main);
      font-family: var(--font-heading);
    }}
    .sheet2-subtitle {{
      font-size: 12.5px;
      color: var(--text-muted);
      margin-top: 4px;
    }}

    .sheet2-grid {{
      display: grid;
      grid-template-columns: 340px 1fr;
      gap: 36px;
      align-items: center;
      margin-bottom: 32px;
    }}
    .donut-wrap {{
      width: 200px;
      height: 200px;
      margin: 18px auto 0;
      display: flex;
      align-items: center;
      justify-content: center;
    }}

    .role-row {{
      display: grid;
      grid-template-columns: 185px 1fr 115px;
      align-items: center;
      gap: 14px;
      padding: 7px 6px;
      border-bottom: 1px solid var(--border-color);
      cursor: pointer;
      border-radius: 6px;
    }}
    .role-row:hover {{ background: var(--bg-subtle); }}
    .role-name {{ font-size: 13px; font-weight: 800; color: var(--text-main); }}
    .role-stats {{ text-align: right; }}
    .role-pct {{ font-size: 13.5px; font-weight: 800; color: var(--text-main); }}
    .role-sub {{ font-size: 10.5px; color: var(--text-muted); }}

    /* Numbered Subcards Grid (01..04): Number + Category Indicator on Top Row, Bold Title Stacked Underneath */
    .subcards-grid {{
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 24px 36px;
      margin-top: 16px;
      padding-top: 18px;
      border-top: 1px solid var(--border-color);
    }}
    .subcard-item {{
      display: flex;
      flex-direction: column;
      align-items: flex-start;
    }}
    .subcard-header-line {{
      display: flex;
      align-items: center;
      gap: 10px;
      margin-bottom: 5px;
    }}
    .subcard-num {{
      font-size: 12px;
      font-weight: 800;
      color: var(--hmo-orange);
    }}
    .subcard-tag {{
      font-size: 10.5px;
      font-weight: 800;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--text-muted);
    }}
    .subcard-title {{
      font-size: 15.5px;
      font-weight: 800;
      color: var(--text-main);
      margin-bottom: 4px;
      padding-left: 26px;
    }}
    .subcard-desc {{
      font-size: 12.5px;
      color: var(--text-secondary);
      padding-left: 26px;
    }}

    /* Interactive Out-of-Template Drilldown Table (Opaque Sticky Header with z-index so rows never bleed through) */
    .drilldown-section {{
      margin-top: 30px;
      padding-top: 24px;
      border-top: 1px solid var(--border-color);
    }}
    .filter-bar {{
      display: flex;
      flex-wrap: wrap;
      gap: 10px;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 14px;
    }}
    .search-input {{
      padding: 8px 12px;
      border: 1px solid var(--border-color);
      border-radius: 8px;
      background: var(--bg-subtle);
      color: var(--text-main);
      font-family: var(--font-body);
      font-size: 12.5px;
      min-width: 260px;
    }}
    .table-wrap {{
      max-height: 380px;
      overflow-y: auto;
      border: 1px solid var(--border-color);
      border-radius: 10px;
      position: relative;
      background: var(--bg-card);
    }}
    table {{
      width: 100%;
      border-collapse: separate;
      border-spacing: 0;
      font-size: 12.5px;
    }}
    thead th {{
      background: var(--bg-subtle);
      color: var(--text-secondary);
      text-align: left;
      font-size: 11px;
      text-transform: uppercase;
      letter-spacing: 0.05em;
      padding: 11px 14px;
      position: sticky;
      top: 0;
      z-index: 25;
      border-bottom: 2px solid var(--border-color);
    }}
    tbody td {{
      padding: 10px 14px;
      border-bottom: 1px solid var(--border-color);
      color: var(--text-main);
      background: var(--bg-card);
    }}
    tbody tr:hover td {{
      background: var(--bg-subtle);
    }}

    @media print {{
      .topbar, .telemetry-bar {{ display: none; }}
      body {{ background: #FFF; padding: 0; }}
      .exec-card {{ box-shadow: none; page-break-after: always; }}
    }}
  </style>
</head>
<body>

  <!-- Top Navbar: Core Innovation Logo + Clean Icon-Only Action Buttons -->
  <header class=""topbar"">
    <div class=""topbar-left"">
      <img src=""{logoCoreLightUri}"" alt=""Core Innovation"" class=""topbar-core-logo logo-light"" />
      <img src=""{logoCoreDarkUri}"" alt=""Core Innovation"" class=""topbar-core-logo logo-dark"" />
      <div class=""topbar-divider""></div>
      <span class=""topbar-title"">Model Health & Template Compliance</span>
    </div>
    <div class=""topbar-actions"">
      <!-- Theme Toggle (Minimalist High-Contrast Moon / Sun Silhouette) -->
      <button class=""icon-btn"" onclick=""document.body.classList.toggle('dark-mode')"" title=""Toggle Night / Light Mode"">
        <svg class=""icon-moon"" viewBox=""0 0 24 24"">
          <path d=""M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z""/>
        </svg>
        <svg class=""icon-sun"" viewBox=""0 0 24 24"">
          <path d=""M12 7a5 5 0 1 0 0 10 5 5 0 0 0 0-10zm0-5a1 1 0 0 1 1 1v2a1 1 0 1 1-2 0V3a1 1 0 0 1 1-1zm0 16a1 1 0 0 1 1 1v2a1 1 0 1 1-2 0v-2a1 1 0 0 1 1-1zm9-7h-2a1 1 0 1 1 0-2h2a1 1 0 1 1 0 2zM5 13H3a1 1 0 1 1 0-2h2a1 1 0 1 1 0 2zm13.36-6.36-1.41 1.41a1 1 0 0 1-1.42-1.41l1.42-1.42a1 1 0 0 1 1.41 1.42zM8.46 16.95l-1.41 1.41a1 1 0 0 1-1.42-1.41l1.42-1.42a1 1 0 0 1 1.41 1.42zm9.9 1.41-1.41-1.41a1 1 0 0 1 1.41-1.42l1.42 1.42a1 1 0 0 1-1.42 1.41zM7.05 8.46 5.64 7.05a1 1 0 0 1 1.41-1.42l1.42 1.42a1 1 0 0 1-1.42 1.41z""/>
        </svg>
      </button>

      <!-- Download CSV (Minimalist Silhouette) -->
      <button class=""icon-btn"" onclick=""exportOutOfTemplateCsv()"" title=""Export Out-of-Template Audit CSV"">
        <svg viewBox=""0 0 24 24"">
          <path d=""M12 3a1 1 0 0 1 1 1v9.59l3.3-3.3a1 1 0 1 1 1.4 1.42l-5 5a1 1 0 0 1-1.4 0l-5-5a1 1 0 1 1 1.4-1.42L11 13.59V4a1 1 0 0 1 1-1zM4 19a1 1 0 0 1 1-1h14a1 1 0 1 1 0 2H5a1 1 0 0 1-1-1z""/>
        </svg>
      </button>

      <!-- Print / Export PDF (Minimalist Silhouette) -->
      <button class=""icon-btn primary"" onclick=""window.print()"" title=""Print / Export PDF"">
        <svg viewBox=""0 0 24 24"">
          <path d=""M7 3h10v4H7V3zm12 6H5a3 3 0 0 0-3 3v5h4v4h12v-4h4v-5a3 3 0 0 0-3-3zm-3 10H8v-5h8v5zm2-6.5a1 1 0 1 1 0-2 1 1 0 0 1 0 2z""/>
        </svg>
      </button>
    </div>
  </header>

  <!-- Live Telemetry Strip -->
  <div class=""telemetry-bar"">
    <div>
      <span class=""pulse-dot""></span>
      <strong>LIVE BIM TELEMETRY</strong> · Generated: {H(dateStr)} · Template: <span class=""hl-orange"">{tplName}</span> ({tplMode})
    </div>
    <div>
      TEMPLATE COMPLIANCE: <span class=""hl-orange"">{d.OverallTemplateCompliancePercent}%</span> &nbsp;|&nbsp;
      OUT-OF-TEMPLATE TYPES: <span class=""hl-navy"">{d.TotalOutOfTemplateTypes}</span> &nbsp;|&nbsp;
      HEALTH SCORE: <span class=""hl-teal"">{d.HealthScore}/100 ({H(d.HealthGrade)})</span>
    </div>
  </div>

  <main class=""container"">

    <!-- ==================== EXECUTIVE SHEET 1 ==================== -->
    <section class=""exec-card"">
      <div class=""hero-grid"">
        <div>
          <div class=""hero-brand-row"">
            <img src=""{logoHLightUri}"" alt=""Hermosillo H"" class=""hero-h-logo logo-light"" />
            <img src=""{logoHDarkUri}"" alt=""Hermosillo H"" class=""hero-h-logo logo-dark"" />
            <div class=""overline"" style=""margin-bottom:0;"">MODEL HEALTH & TEMPLATE COMPLIANCE RESULTS</div>
          </div>
          <h1 class=""hero-title"">Ecosistema Core Innovation — {docTitle}</h1>
          <div class=""hero-meta"">
            <span>Template Baseline: <strong>{tplName}</strong></span>
            <span>Audited Categories: <strong>{numAuditedCategories}</strong></span>
            <span>Audited Types: <strong>{totalTypes}</strong></span>
            <span>Placed Elements: <strong>{totalElements}</strong></span>
            <span>Warnings: <strong>{d.TotalWarnings}</strong></span>
          </div>
          <p class=""hero-summary"">
            Audited <strong>{totalTypes} types/definitions</strong> and <strong>{totalElements} placed elements</strong> across {numAuditedCategories} Revit template categories against
            <span class=""hl-orange"">{tplName}</span>. Currently <span class=""hl-teal"">{inTplTypes} types ({d.OverallTemplateCompliancePercent}%)</span> match the official template baseline,
            while <span class=""hl-orange"">{d.TotalOutOfTemplateTypes} out-of-template / pasted types</span> ({d.TotalOutOfTemplateInstances} placed instances) and
            <strong>{d.TotalWarnings} Revit warnings</strong> require review.
          </p>
        </div>

        <!-- Circular Health Ring -->
        <div class=""gauge-box"">
          <svg width=""128"" height=""128"" viewBox=""0 0 128 128"">
            <circle cx=""64"" cy=""64"" r=""52"" fill=""none"" stroke=""var(--track-bg)"" stroke-width=""9"" />
            <circle cx=""64"" cy=""64"" r=""52"" fill=""none"" stroke=""{ringColor}"" stroke-width=""9""
                    stroke-linecap=""round""
                    stroke-dasharray=""{circ.ToString("F2", CultureInfo.InvariantCulture)}""
                    stroke-dashoffset=""{dashOffset.ToString("F2", CultureInfo.InvariantCulture)}""
                    transform=""rotate(-90 64 64)"" />
            <text x=""64"" y=""59"" text-anchor=""middle"" dominant-baseline=""central""
                  fill=""var(--text-main)"" font-size=""25"" font-weight=""800""
                  style=""font-family: var(--font-heading);"">{d.HealthScore}%</text>
            <text x=""64"" y=""79"" text-anchor=""middle"" dominant-baseline=""central""
                  fill=""var(--text-muted)"" font-size=""10"" font-weight=""600""
                  style=""font-family: var(--font-body);"">{d.OverallTemplateCompliancePercent}% template</text>
          </svg>
          <span class=""gauge-pill"">{H(d.HealthGrade)}</span>
        </div>
      </div>

      <!-- Corporate Target Bar -->
      <div class=""target-section"">
        <div class=""target-header"">
          <span>BIM MODEL HEALTH & TEMPLATE COMPLIANCE INDEX (CORPORATE TARGET 2026)</span>
          <span>Operational Target 75% &nbsp;·&nbsp; Optimal 90%</span>
        </div>
        <div class=""target-track"">
          <div class=""target-fill"" style=""width:{scoreClamp.ToString(CultureInfo.InvariantCulture)}%;""></div>
          <div class=""target-marker"" style=""left:75%;"" title=""Operational Target 75%""></div>
        </div>
        <div class=""target-foot"">Current Health Score: {d.HealthScore}/100 · Template Compliance: {d.OverallTemplateCompliancePercent}%</div>
      </div>

      <!-- Category Horizontal Bar Matrix -->
      <div class=""matrix-header"">
        <span class=""matrix-title"">RESULTS BY TEMPLATE CATEGORY ({numAuditedCategories} AUDITED CATEGORIES — CLICK ROW TO INSPECT)</span>
        <div class=""matrix-legend"">
          <span>■ Template Compliance %</span>
          <span style=""color:var(--hmo-orange);"">| Target Reference (75%)</span>
        </div>
      </div>

      <div>
        {barsSb}
      </div>

      <!-- Bottom Callout Cards -->
      <div class=""callout-grid"">
        <div class=""callout-card"">
          <div>
            <div class=""callout-tag"">STRONGEST TEMPLATE CATEGORY</div>
            <div class=""callout-title"">{bestCatName}</div>
            <div class=""callout-sub"">{H(bestCatSub)}</div>
          </div>
          <div class=""callout-metric"">{bestCatPct}%</div>
        </div>

        <div class=""callout-card orange-tint"">
          <div>
            <div class=""callout-tag"">PRIMARY OUT-OF-TEMPLATE FOCUS</div>
            <div class=""callout-title"">{offenderCatName}</div>
            <div class=""callout-sub"">{H(offenderSub)}</div>
          </div>
          <div class=""callout-metric"">{offenderTypesCount} types</div>
        </div>
      </div>

      <div class=""sheet-footer"">
        <span>Model Health Score: {d.HealthScore}/100 · Verified via Revit MCP Bridge against {tplName}.</span>
        <span>Internal BIM Standards Document · Grupo Hermosillo</span>
      </div>
    </section>

    <!-- ==================== EXECUTIVE SHEET 2 ==================== -->
    <section class=""exec-card sheet2-top-border"">
      <!-- Left-Justified Header (Logo Removed per Request) -->
      <div class=""brand-header"">
        <div class=""overline"">DETAILED TEMPLATE & MODEL HYGIENE BREAKDOWN</div>
        <div class=""sheet2-title"">Category Distribution & Out-of-Template Drilldown</div>
        <div class=""sheet2-subtitle"">Full comparison across Line Styles, Filled Regions, Text Notes, Dimensions, Tags, Levels, Grids, Project Parameters, Views &amp; Families</div>
      </div>

      <div class=""sheet2-grid"">
        <!-- Left: SVG Donut Chart with Exact Mathematical SVG Center Text -->
        <div>
          <div class=""overline"">COMPOSITION BY CATEGORY</div>
          <div style=""font-size:17px; font-weight:800; color:var(--text-main); font-family:var(--font-heading);"">Type Distribution Across Model</div>
          <div class=""donut-wrap"">
            <svg width=""200"" height=""200"" viewBox=""0 0 200 200"" style=""display:block;"">
              {donutSb}
              <text x=""100"" y=""93"" text-anchor=""middle"" dominant-baseline=""central""
                    class=""donut-total-svg"" fill=""var(--text-main)"" font-size=""27"" font-weight=""800"">{totalTypes}</text>
              <text x=""100"" y=""115"" text-anchor=""middle"" dominant-baseline=""central""
                    fill=""var(--hmo-orange)"" font-size=""9.5"" font-weight=""800""
                    letter-spacing=""0.08em"" style=""font-family:var(--font-heading);"">TOTAL TYPES</text>
            </svg>
          </div>
        </div>

        <!-- Right: Category Share Bars -->
        <div>
          <div class=""target-header"" style=""margin-bottom:8px;"">
            <span>TYPES & OUT-OF-TEMPLATE COUNT BY CATEGORY (CLICK TO FILTER TABLE)</span>
            <span style=""cursor:pointer; color:var(--hmo-orange);"" onclick=""filterByCategory('ALL')"">Show All Categories</span>
          </div>
          {rightBarsSb}
        </div>
      </div>

      <!-- Numbered Hygiene & Recommendations (01..04) -->
      <div class=""overline"" style=""color:var(--text-secondary); margin-bottom:4px;"">KEY MODEL HYGIENE INDICATORS & ACTIONABLE RECOMMENDATIONS</div>
      <div class=""subcards-grid"">
        {recsSb}
      </div>

      <!-- Interactive Table of Out-Of-Template / Pasted Types -->
      <div class=""drilldown-section"" id=""drilldownSection"">
        <div class=""filter-bar"">
          <div>
            <div class=""overline"">PINPOINTED NON-STANDARD / PASTED / EXTERNAL TYPES</div>
            <div style=""font-size:16px; font-weight:800; color:var(--text-main); font-family:var(--font-heading);"" id=""tableHeading"">
              All Out-of-Template Types ({d.TotalOutOfTemplateTypes} total)
            </div>
          </div>
          <div style=""display:flex; gap:8px; align-items:center;"">
            <input type=""text"" id=""searchInput"" class=""search-input"" placeholder=""Search type name, family, or category..."" oninput=""renderOutTable()"" />
            <button class=""icon-btn"" onclick=""filterByCategory('ALL')"" title=""Reset Category Filter"">
              <svg viewBox=""0 0 24 24"">
                <path d=""M17.65 6.35A7.95 7.95 0 0 0 12 4a8 8 0 1 0 7.75 10h-2.08A6 6 0 1 1 12 6c1.66 0 3.14.69 4.22 1.78L13 11h7V4l-2.35 2.35z""/>
              </svg>
            </button>
          </div>
        </div>

        <div class=""table-wrap"">
          <table>
            <thead>
              <tr>
                <th>Category</th>
                <th>Type / Style Name</th>
                <th>Family / Subcategory</th>
                <th>Type ID</th>
                <th>Placed Quantity</th>
                <th>Audit Finding</th>
              </tr>
            </thead>
            <tbody id=""outTableBody""></tbody>
          </table>
        </div>
      </div>

      <div class=""sheet-footer"">
        <span>Active Revit Project: {docTitle} · {inTplElements} compliant elements / {d.TotalOutOfTemplateInstances} non-template elements</span>
        <span>Revit MCP Bridge · Phase 5 Model Health Dashboard</span>
      </div>
    </section>

  </main>

  <script>
    const OUT_ITEMS = {outItemsJson};
    let activeCategoryFilter = 'ALL';

    function filterByCategory(cat) {{
      activeCategoryFilter = cat;
      const el = document.getElementById('drilldownSection');
      if (el && cat !== 'ALL') {{
        el.scrollIntoView({{ behavior: 'smooth', block: 'nearest' }});
      }}
      renderOutTable();
    }}

    function renderOutTable() {{
      const tbody = document.getElementById('outTableBody');
      const heading = document.getElementById('tableHeading');
      const q = (document.getElementById('searchInput').value || '').toLowerCase().trim();

      const filtered = OUT_ITEMS.filter(item => {{
        if (activeCategoryFilter !== 'ALL' && item.category !== activeCategoryFilter) return false;
        if (q && !item.name.toLowerCase().includes(q) && !item.family.toLowerCase().includes(q) && !item.category.toLowerCase().includes(q)) return false;
        return true;
      }});

      heading.textContent = activeCategoryFilter === 'ALL'
        ? `Out-of-Template / Non-Standard Types (${{filtered.length}} shown)`
        : `${{activeCategoryFilter}} — Out-of-Template Types (${{filtered.length}} shown)`;

      if (filtered.length === 0) {{
        tbody.innerHTML = `<tr><td colspan=""6"" style=""text-align:center; padding:22px; color:var(--text-muted);"">No out-of-template types found for the current filter.</td></tr>`;
        return;
      }}

      tbody.innerHTML = filtered.map(item => `
        <tr>
          <td><strong>${{escapeHtml(item.category)}}</strong></td>
          <td style=""color:var(--hmo-orange); font-weight:800;"">${{escapeHtml(item.name)}}</td>
          <td>${{escapeHtml(item.family)}}</td>
          <td style=""font-family:monospace;"">${{item.typeId ?? '-'}}</td>
          <td><strong>${{item.instances}} instance(s)</strong></td>
          <td style=""color:var(--text-secondary);"">${{escapeHtml(item.reason)}}</td>
        </tr>
      `).join('');
    }}

    function escapeHtml(s) {{
      return String(s ?? '').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/""/g,'&quot;');
    }}

    function exportOutOfTemplateCsv() {{
      const rows = [['Category','TypeName','FamilyOrSubcategory','TypeId','PlacedInstances','Reason']];
      OUT_ITEMS.forEach(i => rows.push([i.category, i.name, i.family, i.typeId ?? '', i.instances, i.reason]));
      const csv = rows.map(r => r.map(c => `""${{String(c).replace(/""/g,'""""')}}""`).join(',')).join('\r\n');
      const blob = new Blob(['\uFEFF' + csv], {{ type: 'text/csv;charset=utf-8;' }});
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = 'OutOfTemplate_Audit.csv';
      a.click();
    }}

    renderOutTable();
  </script>
</body>
</html>";
    }

    private static string H(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);
}
