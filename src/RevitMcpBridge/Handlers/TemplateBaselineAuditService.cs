using Autodesk.Revit.DB;
using RevitMcpContracts.Dtos;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace RevitMcpBridge.Handlers;

public sealed class TemplateBaselineSnapshot
{
    public string TemplateName { get; set; } = string.Empty;
    public string TemplatePath { get; set; } = string.Empty;
    public DateTime TemplateLastWriteUtc { get; set; }
    public HashSet<string> LineStyles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> FilledRegionTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> TextNoteTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> DimensionTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> TagTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> LevelTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> GridTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ProjectParameters { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ViewTypesAndTemplates { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> FamilyTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Families { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class TemplateBaselineAuditService
{
    private static string BaselinesDir =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RevitMcpBridge",
            "template_baselines");

    public static void PopulateTemplateAudit(
        Document doc,
        CheckModelHealthRequest request,
        CheckModelHealthResponse response)
    {
        string prefix = string.IsNullOrWhiteSpace(request.TemplatePrefix) ? "HMO_" : request.TemplatePrefix.Trim();
        int maxOutItems = request.MaxOutOfTemplateItemsPerCategory > 0 ? request.MaxOutOfTemplateItemsPerCategory : 25;

        // 1. Resolve template (.rte), JSON baseline snapshot, or fallback convention
        var (baseline, mode, detectedName, detectedPath) = ResolveOrExtractBaseline(
            doc,
            request.TemplatePath,
            request.ForceReloadTemplateBaseline);

        response.DetectedTemplateName = detectedName;
        response.DetectedTemplatePath = detectedPath;
        response.TemplateComparisonMode = mode;

        bool IsCompliant(string itemName, string? familyOrSubCat, HashSet<string>? baselineSet)
        {
            if (baselineSet != null && baselineSet.Count > 0)
            {
                if (baselineSet.Contains(itemName))
                    return true;
                if (!string.IsNullOrWhiteSpace(familyOrSubCat) &&
                    baselineSet.Contains($"{familyOrSubCat}:{itemName}"))
                    return true;
                return false;
            }

            // Fallback if no .rte or JSON baseline is available: check naming prefix convention
            return itemName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                   (!string.IsNullOrWhiteSpace(familyOrSubCat) && familyOrSubCat.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }

        string NonCompliantReason(string itemName) =>
            baseline != null
                ? $"Not present in template '{detectedName}' (created out-of-template or pasted/imported)"
                : $"Does not match template prefix '{prefix}'";

        // ---------------------------------------------------------------------------------
        // Category 1: Line Styles
        // ---------------------------------------------------------------------------------
        var lineStylesAudit = new TemplateCategoryAuditDto { Category = "Line Styles" };
        var linesCat = Category.GetCategory(doc, BuiltInCategory.OST_Lines);
        var lineSubCats = new List<Category>();
        if (linesCat?.SubCategories != null)
        {
            foreach (Category sub in linesCat.SubCategories)
            {
                if (sub != null && !string.IsNullOrWhiteSpace(sub.Name))
                    lineSubCats.Add(sub);
            }
        }

        var curveInstanceCountsByStyle = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var allCurves = new FilteredElementCollector(doc)
            .OfClass(typeof(CurveElement))
            .Cast<CurveElement>()
            .ToList();

        foreach (var ce in allCurves)
        {
            string? styleName = ce.LineStyle?.Name;
            if (!string.IsNullOrWhiteSpace(styleName))
            {
                curveInstanceCountsByStyle[styleName] = curveInstanceCountsByStyle.TryGetValue(styleName, out int c) ? c + 1 : 1;
            }
        }

        foreach (var sub in lineSubCats.OrderBy(s => s.Name))
        {
            int instCount = curveInstanceCountsByStyle.TryGetValue(sub.Name, out int c) ? c : 0;
            bool inTemplate = IsCompliant(sub.Name, null, baseline?.LineStyles) ||
                              (sub.Name.StartsWith("<") && sub.Name.EndsWith(">")); // Built-in system line styles

            RecordAuditItem(lineStylesAudit, (int)sub.Id.Value, sub.Name, "Lines", instCount, inTemplate, NonCompliantReason(sub.Name), maxOutItems);
        }
        response.TemplateAuditCategories.Add(lineStylesAudit);

        // ---------------------------------------------------------------------------------
        // Category 2: Filled Regions
        // ---------------------------------------------------------------------------------
        var filledRegionsAudit = AuditStandardElementTypeCategory<FilledRegionType, FilledRegion>(
            doc,
            "Filled Regions",
            baseline?.FilledRegionTypes,
            IsCompliant,
            NonCompliantReason,
            maxOutItems);
        response.TemplateAuditCategories.Add(filledRegionsAudit);

        // ---------------------------------------------------------------------------------
        // Category 3: Text Notes
        // ---------------------------------------------------------------------------------
        var textNotesAudit = AuditStandardElementTypeCategory<TextNoteType, TextNote>(
            doc,
            "Text Notes",
            baseline?.TextNoteTypes,
            IsCompliant,
            NonCompliantReason,
            maxOutItems);
        response.TemplateAuditCategories.Add(textNotesAudit);

        // ---------------------------------------------------------------------------------
        // Category 4: Dimensions
        // ---------------------------------------------------------------------------------
        var dimAudit = new TemplateCategoryAuditDto { Category = "Dimensions" };
        var dimTypes = new FilteredElementCollector(doc)
            .OfClass(typeof(DimensionType))
            .Cast<DimensionType>()
            .Where(dt => !string.IsNullOrWhiteSpace(dt.Name))
            .ToList();

        var dimCountsByType = new FilteredElementCollector(doc)
            .OfClass(typeof(Dimension))
            .Cast<Dimension>()
            .Where(d => d.GetTypeId() != ElementId.InvalidElementId)
            .GroupBy(d => d.GetTypeId().Value)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var dt in dimTypes.OrderBy(x => x.Name))
        {
            int instCount = dimCountsByType.TryGetValue(dt.Id.Value, out int c) ? c : 0;
            bool inTemplate = IsCompliant(dt.Name, dt.FamilyName, baseline?.DimensionTypes);
            RecordAuditItem(dimAudit, (int)dt.Id.Value, dt.Name, dt.FamilyName, instCount, inTemplate, NonCompliantReason(dt.Name), maxOutItems);
        }
        response.TemplateAuditCategories.Add(dimAudit);

        // ---------------------------------------------------------------------------------
        // Category 5: Tags
        // ---------------------------------------------------------------------------------
        var tagsAudit = new TemplateCategoryAuditDto { Category = "Tags" };
        var tagSymbols = new FilteredElementCollector(doc)
            .OfClass(typeof(FamilySymbol))
            .Cast<FamilySymbol>()
            .Where(fs => IsTagCategory(fs.Category))
            .ToList();

        var tagCountsByType = new Dictionary<long, int>();
        foreach (var tag in new FilteredElementCollector(doc).OfClass(typeof(IndependentTag)).ToElements())
        {
            long tid = tag.GetTypeId().Value;
            if (tid > 0) tagCountsByType[tid] = tagCountsByType.TryGetValue(tid, out int c) ? c + 1 : 1;
        }
        foreach (var sTag in new FilteredElementCollector(doc).OfClass(typeof(SpatialElementTag)).ToElements())
        {
            long tid = sTag.GetTypeId().Value;
            if (tid > 0) tagCountsByType[tid] = tagCountsByType.TryGetValue(tid, out int c) ? c + 1 : 1;
        }

        foreach (var ts in tagSymbols.OrderBy(x => x.FamilyName).ThenBy(x => x.Name))
        {
            int instCount = tagCountsByType.TryGetValue(ts.Id.Value, out int c) ? c : 0;
            bool inTemplate = IsCompliant(ts.Name, ts.FamilyName, baseline?.TagTypes);
            RecordAuditItem(tagsAudit, (int)ts.Id.Value, ts.Name, ts.FamilyName, instCount, inTemplate, NonCompliantReason(ts.Name), maxOutItems);
        }
        response.TemplateAuditCategories.Add(tagsAudit);

        // ---------------------------------------------------------------------------------
        // Category 6: Levels
        // ---------------------------------------------------------------------------------
        var levelsAudit = AuditStandardElementTypeCategory<LevelType, Level>(
            doc,
            "Levels",
            baseline?.LevelTypes,
            IsCompliant,
            NonCompliantReason,
            maxOutItems);
        response.TemplateAuditCategories.Add(levelsAudit);

        // ---------------------------------------------------------------------------------
        // Category 7: Grids
        // ---------------------------------------------------------------------------------
        var gridsAudit = AuditStandardElementTypeCategory<GridType, Grid>(
            doc,
            "Grids",
            baseline?.GridTypes,
            IsCompliant,
            NonCompliantReason,
            maxOutItems);
        response.TemplateAuditCategories.Add(gridsAudit);

        // ---------------------------------------------------------------------------------
        // Category 8: Project Parameters
        // ---------------------------------------------------------------------------------
        var projParamsAudit = new TemplateCategoryAuditDto { Category = "Project Parameters" };
        var bindingMap = doc.ParameterBindings;
        var it = bindingMap.ForwardIterator();
        it.Reset();
        while (it.MoveNext())
        {
            if (it.Key is Definition def && !string.IsNullOrWhiteSpace(def.Name))
            {
                int boundCatCount = (it.Current as ElementBinding)?.Categories?.Size ?? 0;
                bool inTemplate = IsCompliant(def.Name, null, baseline?.ProjectParameters);
                RecordAuditItem(projParamsAudit, null, def.Name, "ParameterBinding", boundCatCount, inTemplate, NonCompliantReason(def.Name), maxOutItems);
            }
        }
        response.TemplateAuditCategories.Add(projParamsAudit);

        // ---------------------------------------------------------------------------------
        // Category 9: Views (ViewFamilyTypes & View Templates)
        // ---------------------------------------------------------------------------------
        var viewsAudit = new TemplateCategoryAuditDto { Category = "Views" };
        var viewFamilyTypes = new FilteredElementCollector(doc)
            .OfClass(typeof(ViewFamilyType))
            .Cast<ViewFamilyType>()
            .ToList();

        var allViews = new FilteredElementCollector(doc)
            .OfClass(typeof(View))
            .Cast<View>()
            .Where(v => v.ViewType != ViewType.ProjectBrowser && v.ViewType != ViewType.SystemBrowser)
            .ToList();

        var nonTemplateViews = allViews.Where(v => !v.IsTemplate).ToList();
        var viewCountsByVft = nonTemplateViews
            .Where(v => v.GetTypeId() != ElementId.InvalidElementId)
            .GroupBy(v => v.GetTypeId().Value)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var vft in viewFamilyTypes.OrderBy(x => x.Name))
        {
            int instCount = viewCountsByVft.TryGetValue(vft.Id.Value, out int c) ? c : 0;
            bool inTemplate = IsCompliant(vft.Name, vft.ViewFamily.ToString(), baseline?.ViewTypesAndTemplates);
            RecordAuditItem(viewsAudit, (int)vft.Id.Value, vft.Name, vft.ViewFamily.ToString(), instCount, inTemplate, NonCompliantReason(vft.Name), maxOutItems);
        }
        response.TemplateAuditCategories.Add(viewsAudit);

        // ---------------------------------------------------------------------------------
        // Category 10: Families (Loadable Model & Detail Family Types)
        // ---------------------------------------------------------------------------------
        var familiesAudit = new TemplateCategoryAuditDto { Category = "Families" };
        var familySymbols = new FilteredElementCollector(doc)
            .OfClass(typeof(FamilySymbol))
            .Cast<FamilySymbol>()
            .Where(fs => !IsTagCategory(fs.Category))
            .ToList();

        var famInstanceCounts = new FilteredElementCollector(doc)
            .OfClass(typeof(FamilyInstance))
            .Cast<FamilyInstance>()
            .GroupBy(fi => fi.GetTypeId().Value)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var fs in familySymbols.OrderBy(x => x.FamilyName).ThenBy(x => x.Name))
        {
            int instCount = famInstanceCounts.TryGetValue(fs.Id.Value, out int c) ? c : 0;
            bool inTemplate = IsCompliant(fs.Name, fs.FamilyName, baseline?.FamilyTypes) ||
                              (baseline?.Families != null && baseline.Families.Contains(fs.FamilyName));
            RecordAuditItem(familiesAudit, (int)fs.Id.Value, fs.Name, fs.FamilyName, instCount, inTemplate, NonCompliantReason($"{fs.FamilyName}: {fs.Name}"), maxOutItems);
        }
        response.TemplateAuditCategories.Add(familiesAudit);

        // ---------------------------------------------------------------------------------
        // Rollup Totals
        // ---------------------------------------------------------------------------------
        int totalTypes = response.TemplateAuditCategories.Sum(c => c.TotalTypesCount);
        int inTemplateTypes = response.TemplateAuditCategories.Sum(c => c.InTemplateTypesCount);
        response.TotalOutOfTemplateTypes = response.TemplateAuditCategories.Sum(c => c.OutOfTemplateTypesCount);
        response.TotalOutOfTemplateInstances = response.TemplateAuditCategories.Sum(c => c.OutOfTemplateElementsCount);

        response.OverallTemplateCompliancePercent = totalTypes > 0
            ? Math.Round((double)inTemplateTypes / totalTypes * 100.0, 1)
            : 100.0;
    }

    private static TemplateCategoryAuditDto AuditStandardElementTypeCategory<TType, TInstance>(
        Document doc,
        string categoryLabel,
        HashSet<string>? baselineSet,
        Func<string, string?, HashSet<string>?, bool> isCompliant,
        Func<string, string> reasonBuilder,
        int maxOutItems)
        where TType : ElementType
        where TInstance : Element
    {
        var dto = new TemplateCategoryAuditDto { Category = categoryLabel };

        var types = new FilteredElementCollector(doc)
            .OfClass(typeof(TType))
            .Cast<TType>()
            .ToList();

        var instanceCounts = new FilteredElementCollector(doc)
            .OfClass(typeof(TInstance))
            .Cast<TInstance>()
            .Where(e => e.GetTypeId() != ElementId.InvalidElementId)
            .GroupBy(e => e.GetTypeId().Value)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var t in types.OrderBy(x => x.Name))
        {
            int instCount = instanceCounts.TryGetValue(t.Id.Value, out int c) ? c : 0;
            bool inTemplate = isCompliant(t.Name, t.FamilyName, baselineSet);
            RecordAuditItem(dto, (int)t.Id.Value, t.Name, t.FamilyName, instCount, inTemplate, reasonBuilder(t.Name), maxOutItems);
        }

        return dto;
    }

    private static void RecordAuditItem(
        TemplateCategoryAuditDto dto,
        int? typeId,
        string name,
        string? subCatOrFamily,
        int instanceCount,
        bool inTemplate,
        string reason,
        int maxOutItems)
    {
        dto.TotalTypesCount++;
        dto.TotalElementsCount += instanceCount;

        if (inTemplate)
        {
            dto.InTemplateTypesCount++;
            dto.InTemplateElementsCount += instanceCount;
        }
        else
        {
            dto.OutOfTemplateTypesCount++;
            dto.OutOfTemplateElementsCount += instanceCount;

            if (dto.OutOfTemplateTypes.Count < maxOutItems)
            {
                dto.OutOfTemplateTypes.Add(new OutOfTemplateTypeItemDto
                {
                    TypeId = typeId,
                    Name = name,
                    SubCategoryOrFamily = subCatOrFamily,
                    InstanceCount = instanceCount,
                    Reason = reason
                });
            }
            else
            {
                dto.Truncated = true;
            }
        }
    }

    private static bool IsTagCategory(Category? cat)
    {
        if (cat == null) return false;
        try
        {
            if (cat.IsTagCategory) return true;
        }
        catch { }
        return cat.BuiltInCategory.ToString().EndsWith("Tags", StringComparison.OrdinalIgnoreCase);
    }

    private static (TemplateBaselineSnapshot? Baseline, string Mode, string DetectedName, string? DetectedPath) ResolveOrExtractBaseline(
        Document activeDoc,
        string? requestedTemplatePath,
        bool forceReload)
    {
        try
        {
            Directory.CreateDirectory(BaselinesDir);

            // 1. Direct JSON baseline snapshot support (great for sanitized demos or CI standards)
            if (!string.IsNullOrWhiteSpace(requestedTemplatePath) &&
                requestedTemplatePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                File.Exists(requestedTemplatePath))
            {
                var jsonBaseline = JsonSerializer.Deserialize<TemplateBaselineSnapshot>(File.ReadAllText(requestedTemplatePath));
                if (jsonBaseline != null)
                {
                    string name = string.IsNullOrWhiteSpace(jsonBaseline.TemplateName)
                        ? Path.GetFileNameWithoutExtension(requestedTemplatePath)
                        : jsonBaseline.TemplateName;
                    return (jsonBaseline, "JsonBaselineSnapshot", name, requestedTemplatePath);
                }
            }

            // 2. Discover .rte path from request or from Revit.ini DefaultTemplate
            string? rtePath = requestedTemplatePath;
            string? iniTemplateName = null;

            if (string.IsNullOrWhiteSpace(rtePath))
            {
                string revitVersion = activeDoc.Application?.VersionNumber ?? "2026";
                (iniTemplateName, rtePath) = TryDiscoverTemplateFromRevitIni(revitVersion);
            }

            string templateName = !string.IsNullOrWhiteSpace(iniTemplateName)
                ? iniTemplateName!
                : (!string.IsNullOrWhiteSpace(rtePath) ? Path.GetFileNameWithoutExtension(rtePath) : "Demo_Standard_Baseline");

            string safeCacheFileName = string.Join("_", templateName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)) + ".json";
            string cachePath = Path.Combine(BaselinesDir, safeCacheFileName);

            // 3. Check if we already have an up-to-date cached baseline JSON on disk
            if (!forceReload && File.Exists(cachePath))
            {
                var cached = JsonSerializer.Deserialize<TemplateBaselineSnapshot>(File.ReadAllText(cachePath));
                if (cached != null)
                {
                    if (string.IsNullOrWhiteSpace(rtePath) || !File.Exists(rtePath) ||
                        Math.Abs((File.GetLastWriteTimeUtc(rtePath) - cached.TemplateLastWriteUtc).TotalSeconds) < 2)
                    {
                        return (cached, "CachedTemplateBaseline", cached.TemplateName, cached.TemplatePath);
                    }
                }
            }

            // 4. If .rte exists on disk, open it silently in the background, extract the baseline, close it, and cache locally
            if (!string.IsNullOrWhiteSpace(rtePath) && File.Exists(rtePath))
            {
                var app = activeDoc.Application;
                Document? tplDoc = null;
                try
                {
                    tplDoc = app?.OpenDocumentFile(rtePath);
                    if (tplDoc != null)
                    {
                        var snapshot = ExtractSnapshotFromDocument(tplDoc, templateName, rtePath);
                        File.WriteAllText(cachePath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
                        return (snapshot, "LiveRteTemplateBaseline", templateName, rtePath);
                    }
                }
                finally
                {
                    try { tplDoc?.Close(false); } catch { }
                }
            }

            // 5. Check if any previously cached baseline exists locally (offline support)
            var anyCachedFile = Directory.GetFiles(BaselinesDir, "*.json").FirstOrDefault();
            if (anyCachedFile != null)
            {
                var fallbackCached = JsonSerializer.Deserialize<TemplateBaselineSnapshot>(File.ReadAllText(anyCachedFile));
                if (fallbackCached != null)
                {
                    return (fallbackCached, "OfflineCachedTemplateBaseline", fallbackCached.TemplateName, fallbackCached.TemplatePath);
                }
            }

            // 6. Bundled sanitized demo baseline fallback (ships alongside RevitMcpBridge.dll for zero-config demos)
            string? asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (!string.IsNullOrWhiteSpace(asmDir))
            {
                string bundledDemoJson = Path.Combine(asmDir, "demo_template_baseline.json");
                if (File.Exists(bundledDemoJson))
                {
                    var demoSnap = JsonSerializer.Deserialize<TemplateBaselineSnapshot>(File.ReadAllText(bundledDemoJson));
                    if (demoSnap != null)
                    {
                        return (demoSnap, "DemoBaselineSnapshot", demoSnap.TemplateName, "demo_template_baseline.json");
                    }
                }
            }

            return (null, "PrefixConventionFallback", templateName, rtePath);
        }
        catch
        {
            return (null, "PrefixConventionFallback", "Demo_Standard_Baseline", requestedTemplatePath);
        }
    }

    private static TemplateBaselineSnapshot ExtractSnapshotFromDocument(Document tplDoc, string templateName, string rtePath)
    {
        var snap = new TemplateBaselineSnapshot
        {
            TemplateName = templateName,
            TemplatePath = rtePath,
            TemplateLastWriteUtc = File.Exists(rtePath) ? File.GetLastWriteTimeUtc(rtePath) : DateTime.UtcNow
        };

        // 1. Line Styles
        var linesCat = Category.GetCategory(tplDoc, BuiltInCategory.OST_Lines);
        if (linesCat?.SubCategories != null)
        {
            foreach (Category sub in linesCat.SubCategories)
            {
                if (sub != null && !string.IsNullOrWhiteSpace(sub.Name))
                    snap.LineStyles.Add(sub.Name);
            }
        }

        // 2. Filled Regions
        foreach (var frt in new FilteredElementCollector(tplDoc).OfClass(typeof(FilledRegionType)).Cast<FilledRegionType>())
        {
            if (!string.IsNullOrWhiteSpace(frt.Name))
                snap.FilledRegionTypes.Add(frt.Name);
        }

        // 3. Text Notes
        foreach (var tnt in new FilteredElementCollector(tplDoc).OfClass(typeof(TextNoteType)).Cast<TextNoteType>())
        {
            if (!string.IsNullOrWhiteSpace(tnt.Name))
                snap.TextNoteTypes.Add(tnt.Name);
        }

        // 4. Dimensions
        foreach (var dt in new FilteredElementCollector(tplDoc).OfClass(typeof(DimensionType)).Cast<DimensionType>())
        {
            if (!string.IsNullOrWhiteSpace(dt.Name))
            {
                snap.DimensionTypes.Add(dt.Name);
                snap.DimensionTypes.Add($"{dt.FamilyName}:{dt.Name}");
            }
        }

        // 5. Tags & 10. Families
        foreach (var fs in new FilteredElementCollector(tplDoc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>())
        {
            if (IsTagCategory(fs.Category))
            {
                snap.TagTypes.Add(fs.Name);
                snap.TagTypes.Add($"{fs.FamilyName}:{fs.Name}");
            }
            else
            {
                snap.FamilyTypes.Add(fs.Name);
                snap.FamilyTypes.Add($"{fs.FamilyName}:{fs.Name}");
                if (!string.IsNullOrWhiteSpace(fs.FamilyName))
                    snap.Families.Add(fs.FamilyName);
            }
        }

        // 6. Levels
        foreach (var lt in new FilteredElementCollector(tplDoc).OfClass(typeof(LevelType)).Cast<LevelType>())
        {
            if (!string.IsNullOrWhiteSpace(lt.Name))
                snap.LevelTypes.Add(lt.Name);
        }

        // 7. Grids
        foreach (var gt in new FilteredElementCollector(tplDoc).OfClass(typeof(GridType)).Cast<GridType>())
        {
            if (!string.IsNullOrWhiteSpace(gt.Name))
                snap.GridTypes.Add(gt.Name);
        }

        // 8. Project Parameters
        var it = tplDoc.ParameterBindings.ForwardIterator();
        it.Reset();
        while (it.MoveNext())
        {
            if (it.Key is Definition def && !string.IsNullOrWhiteSpace(def.Name))
                snap.ProjectParameters.Add(def.Name);
        }

        // 9. Views (ViewFamilyTypes + View Templates)
        foreach (var vft in new FilteredElementCollector(tplDoc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>())
        {
            if (!string.IsNullOrWhiteSpace(vft.Name))
            {
                snap.ViewTypesAndTemplates.Add(vft.Name);
                snap.ViewTypesAndTemplates.Add($"{vft.ViewFamily}:{vft.Name}");
            }
        }
        foreach (var v in new FilteredElementCollector(tplDoc).OfClass(typeof(View)).Cast<View>().Where(v => v.IsTemplate))
        {
            if (!string.IsNullOrWhiteSpace(v.Name))
                snap.ViewTypesAndTemplates.Add(v.Name);
        }

        return snap;
    }

    /// <summary>
    /// Reads the active Revit version's Revit.ini to automatically discover a configured project template (.rte).
    /// Prioritizes custom organization templates configured in Revit Options before falling back to stock Autodesk templates.
    /// </summary>
    private static (string? Name, string? Path) TryDiscoverTemplateFromRevitIni(string revitVersion)
    {
        try
        {
            string revitIni = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Autodesk",
                "Revit",
                $"Autodesk Revit {revitVersion}",
                "Revit.ini");

            if (!File.Exists(revitIni))
                return (null, null);

            (string Name, string Path)? stockFallback = null;

            foreach (var rawLine in File.ReadAllLines(revitIni))
            {
                var line = rawLine.Trim();
                if (!line.StartsWith("DefaultTemplate=", StringComparison.OrdinalIgnoreCase))
                    continue;

                string valuePart = line.Substring("DefaultTemplate=".Length);
                var entries = valuePart.Split(',', StringSplitOptions.RemoveEmptyEntries);

                foreach (var entry in entries)
                {
                    var eqIdx = entry.IndexOf('=');
                    if (eqIdx <= 0) continue;

                    string name = entry.Substring(0, eqIdx).Trim();
                    string path = entry.Substring(eqIdx + 1).Trim();

                    if (!File.Exists(path))
                        continue;

                    bool isStockAutodeskPath = path.Contains("ProgramData\\Autodesk\\RVT", StringComparison.OrdinalIgnoreCase);
                    if (!isStockAutodeskPath)
                    {
                        return (name, path);
                    }

                    stockFallback ??= (name, path);
                }
            }

            if (stockFallback.HasValue)
                return stockFallback.Value;
        }
        catch { }

        return (null, null);
    }
}
