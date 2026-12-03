# Tool Reference: `check_model_health`

## Purpose
Runs a comprehensive **BIM Model Health & Revit Template (`.rte`) Compliance Audit** on the active Revit document and generates a two-sheet interactive **Hermosillo / Core Innovation Executive HTML Dashboard**.

### What It Audits
1. **Automatic Template Identification & Baseline Caching**:
   - Auto-detects the configured organization or project template from Revit's `Revit.ini` (`DefaultTemplate=`), or accepts an explicit `.rte` path or sanitized `.json` baseline snapshot via `templatePath`.
   - Extracts and caches the template catalog locally to `%APPDATA%\RevitMcpBridge\template_baselines\<TemplateName>.json` so repeat audits run in milliseconds and work offline.
   - Includes a zero-leak synthetic demo baseline (`samples/demo_template_baseline.json`) for instant testing when no `.rte` is configured.
2. **10-Category Template Compliance & Placed Element Quantity Audit**:
   Audits both **type definitions** and **placed element/instance quantities**, separating **In-Template** vs. **Out-of-Template / Pasted / Imported** items across:
   - **Line Styles** (`OST_Lines` subcategories & `CurveElement` instance counts)
   - **Filled Regions** (`FilledRegionType` & `FilledRegion` instance counts)
   - **Text Notes** (`TextNoteType` & `TextNote` instance counts)
   - **Dimensions** (`DimensionType` & `Dimension` instance counts)
   - **Tags** (Tag `FamilySymbol`s & `IndependentTag` / `SpatialElementTag` instance counts)
   - **Levels** (`LevelType` & `Level` instance counts)
   - **Grids** (`GridType` & `Grid` instance counts)
   - **Project Parameters** (`ParameterBindings` definitions & bound category counts)
   - **Views** (`ViewFamilyType`s / View Templates & non-template `View` instance counts)
   - **Families** (Loadable `FamilySymbol` types & placed `FamilyInstance` counts)
3. **General Model Hygiene**:
   - Active Revit warnings (`doc.GetWarnings()`) grouped by frequency with sample failing Element IDs
   - In-place families (`Family.IsInPlace`)
   - Imported CAD vs. Linked CAD (`ImportInstance.IsLinked`) and Revit Links
   - Unplaced or zero-area rooms (`OST_Rooms`)
   - Printable views not placed on sheets
   - Composite `healthScore` (`0–100`), `healthGrade` (`Excellent`, `Good`, `Fair`, `Needs Attention`), and prioritized `recommendations`
4. **Interactive Executive HTML Dashboard (`generateHtmlReport: true`)**:
   - Renders `Documents\RevitMcpExports\ModelHealth_<DocumentTitle>.html` with embedded Core Innovation & Grupo Hermosillo branding, Light/Night theme toggle, SVG circular health ring & category donut chart, interactive search/filter drilldown table, one-click CSV export, and Print/PDF layout.

---

## Input Parameters (`CheckModelHealthRequest`)

| Parameter | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `maxWarningGroups` | `int` | `15` | Maximum number of grouped Revit warning categories to return. |
| `templatePath` | `string?` | `null` | Optional path to a `.rte` Revit template file or `.json` baseline snapshot. If omitted, auto-detects from `Revit.ini` or uses the cached/demo baseline. |
| `templatePrefix` | `string` | `"HMO_"` | Naming prefix evaluated when operating in `PrefixConventionFallback` mode. |
| `forceReloadTemplateBaseline` | `bool` | `false` | Forces re-extracting the `.rte` baseline instead of reading the cached JSON snapshot. |
| `maxOutOfTemplateItemsPerCategory` | `int` | `25` | Maximum number of non-compliant types returned per category in the drilldown list. |
| `generateHtmlReport` | `bool` | `true` | Generates the standalone interactive HTML dashboard file. |
| `openHtmlInBrowser` | `bool` | `true` | Automatically launches the generated HTML dashboard in your default web browser. |
| `htmlOutputPath` | `string?` | `null` | Optional custom output path for the HTML file. Defaults to `Documents\RevitMcpExports\ModelHealth_<Project>.html`. |

## Example JSON Payload (`POST /tools/check-model-health`)

```json
{
  "maxWarningGroups": 15,
  "templatePath": null,
  "templatePrefix": "HMO_",
  "forceReloadTemplateBaseline": false,
  "maxOutOfTemplateItemsPerCategory": 25,
  "generateHtmlReport": true,
  "openHtmlInBrowser": true,
  "htmlOutputPath": null
}
```
