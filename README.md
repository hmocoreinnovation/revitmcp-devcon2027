<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/logo_core_dark.png">
    <source media="(prefers-color-scheme: light)" srcset="docs/assets/logo_core_light.png">
    <img alt="Grupo Hermosillo — Core Innovation" src="docs/assets/logo_core_light.png" height="64">
  </picture>

  <h1>Revit MCP — BIM Model Health & Template Compliance Tool</h1>
  <p><strong>Grupo Hermosillo · Core Innovation</strong> — Open Demo & Drop-In MCP Tool</p>

  <p>
    <a href="https://www.autodesk.com/autodesk-university/class/Industrialized-Revit-How-We-Turned-Tilt-Up-and-Precast-into-a-Productized-Delivery-System-2026"><strong>Watch Part 1: Autodesk University 2026 Class</strong></a>
    &nbsp;·&nbsp;
    <a href="#quick-start-running-the-standalone-demo"><strong>Run the Demo</strong></a>
    &nbsp;·&nbsp;
    <a href="docs/INTEGRATE_INTO_YOUR_MCP.md"><strong>Add to Your Own MCP</strong></a>
    &nbsp;·&nbsp;
    <a href="samples/Sample_ModelHealth_Dashboard.html"><strong>Sample HTML Dashboard</strong></a>
  </p>
</div>

---

## Context: Part 2 of Our Autodesk University 2026 Session

> **Recommended Pre-Watch / Context:**
> During our Autodesk University 2026 class, we introduced how **Model Context Protocol (MCP)** connects AI assistants directly to standardized BIM delivery workflows. This repository serves as the **hands-on continuation (Part 2)** of that session—releasing a functional, self-contained **Model Health & Template Compliance Tool (`check_model_health`)** that you can test as a live demo or incorporate directly into your own Revit MCP server.
>
> **[Industrialized Revit: How We Turned Tilt-Up and Precast into a Productized Delivery System (AU 2026)](https://www.autodesk.com/autodesk-university/class/Industrialized-Revit-How-We-Turned-Tilt-Up-and-Precast-into-a-Productized-Delivery-System-2026)**

In a productized BIM environment, automated geometry and shop-drawing pipelines depend on strict adherence to template standards. Pasted CAD styles, ad-hoc text/dimension types, in-place families, and unresolved warnings degrade downstream automation. The **`check_model_health`** MCP tool lets any AI assistant audit an active Revit model in seconds and generate a two-sheet **Core Innovation Executive HTML Dashboard**.

---

## What `check_model_health` Does

1. **10-Category Revit Template (`.rte`) Compliance & Quantity Audit**
   Compares both **type definitions** and **placed instance quantities** (In-Template vs. Out-of-Template / Pasted / Imported) across:
   - **Line Styles** · **Filled Regions** · **Text Notes** · **Dimensions** · **Tags**
   - **Levels** · **Grids** · **Project Parameters** · **Views & View Templates** · **Loadable Families**
2. **Core Model Hygiene Telemetry**
   - Grouped Revit Warnings (`doc.GetWarnings()`) with sample failing Element IDs
   - Imported CAD vs. Linked CAD instances & Revit Links
   - In-Place Families & Unplaced / Zero-Area Rooms
   - Printable Views not placed on Sheets
   - Composite **Health Score (`0–100`)**, **Grade**, and prioritized **Recommendations**
3. **Interactive Core Innovation Executive HTML Dashboard**
   - Two-sheet executive layout featuring **Grupo Hermosillo / Core Innovation** branding (Light & Night Mode, SVG health gauge, category donut chart, interactive search/category drilldown table, one-click CSV export, and Print/PDF view).
   - Want to preview the dashboard before opening Revit? Open [`samples/Sample_ModelHealth_Dashboard.html`](samples/Sample_ModelHealth_Dashboard.html) in any browser!
4. **Zero Proprietary `.rte` Required (Bring Your Own Standards)**
   - No proprietary company `.rte` files are bundled in this repository.
   - Out of the box, the tool automatically discovers **your own configured `.rte` template** from Revit's `Revit.ini` (and caches a lightweight JSON baseline locally in `%APPDATA%\RevitMcpBridge\template_baselines\`), accepts any custom `.rte` path, or falls back to the included synthetic [`samples/demo_template_baseline.json`](samples/demo_template_baseline.json) for zero-config demos.

---

## Repository Structure

```text
revitmcp-devcon2027/
├── Build-Demo.ps1                         # One-command build & optional .addin installer
├── RevitMcpHealthCheckDemo.sln            # Focused .NET 8 solution (Contracts + Bridge + Server)
├── manifests/
│   └── RevitMcpBridge.addin               # Revit Add-in manifest template
├── samples/
│   ├── demo_template_baseline.json        # Sanitized synthetic baseline for instant demos
│   └── Sample_ModelHealth_Dashboard.html  # Pre-rendered interactive Executive HTML Dashboard
├── docs/
│   ├── INTEGRATE_INTO_YOUR_MCP.md         # Step-by-step guide to add this tool to your own MCP
│   └── tools/check_model_health.md        # Full parameter & schema reference
└── src/
    ├── RevitMcpContracts/                 # Shared DTOs (CheckModelHealthRequest / Response)
    ├── RevitMcpBridge/                    # Revit 2026 Add-in (HTTP Bridge + Audit Engine + HTML Generator)
    └── RevitMcpServer/                    # MCP Stdio Server exposing CheckModelHealth to AI clients
```

---

## Quick Start: Running the Standalone Demo

### Prerequisites
- **Windows 10/11 (x64)**
- **[.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)**
- **Autodesk Revit 2026** *(uses `Nice3point.Revit.Api` NuGet packages—Revit does not even need to be open during compilation, and you can adjust package versions in `RevitMcpBridge.csproj` for other Revit releases)*
- Any MCP-compatible AI client (**Claude Desktop**, **Cursor**, **VS Code GitHub Copilot**, **Antigravity**, etc.)

### Step 1 — Clone, Build & Register the Revit Add-in
Open **PowerShell** in the repository root and run:

```powershell
git clone https://github.com/hmocoreinnovation/revitmcp-devcon2027.git
cd revitmcp-devcon2027

# Compiles the Bridge + MCP Server and installs the .addin manifest into %APPDATA%\Autodesk\Revit\Addins\2026
.\Build-Demo.ps1 -InstallAddin
```

*(Make sure Revit is closed while building so `RevitMcpBridge.dll` is not locked.)*

### Step 2 — Connect Your MCP Client
`Build-Demo.ps1` prints the exact JSON snippet with your local path to `dist\RevitMcpServer\RevitMcpServer.exe`. Add it to your AI client's MCP configuration—for example, in **Claude Desktop** (`%APPDATA%\Claude\claude_desktop_config.json`):

```json
{
  "mcpServers": {
    "revit-health-demo": {
      "command": "C:\\path\\to\\revitmcp-devcon2027\\dist\\RevitMcpServer\\RevitMcpServer.exe",
      "args": []
    }
  }
}
```

Restart your AI client so it loads `revit-health-demo`.

### Step 3 — Launch Revit & Execute the Demo!
1. Open **Autodesk Revit 2026** (accept *"Always Load"* if prompted for `RevitMcpBridge`).
2. Open **any Revit project (`.rvt`)**—for example, Autodesk's sample *Snowdon Towers* project or one of your own models.
3. **Trigger via AI Assistant (MCP):** Ask your AI client any of these prompts:
   - *"Check if the Revit MCP bridge is connected, then run a full model health check on the active model."*
   - *"Run `check_model_health` comparing this model against `C:\MyStandards\CompanyTemplate.rte` and summarize the top 3 categories with out-of-template types."*
   - *"Audit this Revit model's health and tell me which pasted CAD line styles or non-standard families should be cleaned up first."*
4. **Or Trigger Directly in Revit's Ribbon:** Go to the **`Revit MCP`** ribbon tab → **`Core Innovation`** panel → click **`Model Health Check`**.

Within seconds, the interactive **Core Innovation Executive HTML Dashboard** (`Documents\RevitMcpExports\ModelHealth_<Project>.html`) will open automatically in your default browser, and the AI assistant will receive the full structured JSON telemetry to answer follow-up questions!

---

## Incorporating `check_model_health` into Your Own MCP

Want to add **only** the Model Health Check tool into an existing Revit MCP server (in **C#**, **Python / FastMCP**, or **TypeScript**)?

Read the step-by-step integration guide: **[`docs/INTEGRATE_INTO_YOUR_MCP.md`](docs/INTEGRATE_INTO_YOUR_MCP.md)**

| File to Copy | Layer | Responsibility |
| :--- | :--- | :--- |
| [`CheckModelHealthDtos.cs`](src/RevitMcpContracts/Dtos/CheckModelHealthDtos.cs) | Contracts | Request/Response DTOs |
| [`ModelHealthCheckHandler.cs`](src/RevitMcpBridge/Handlers/ModelHealthCheckHandler.cs) | Revit Add-in | Warnings, CAD, rooms, views & health score |
| [`TemplateBaselineAuditService.cs`](src/RevitMcpBridge/Handlers/TemplateBaselineAuditService.cs) | Revit Add-in | `.rte` / JSON baseline discovery, caching & 10-category audit |
| [`ModelHealthHtmlReportGenerator.cs`](src/RevitMcpBridge/Handlers/ModelHealthHtmlReportGenerator.cs) + `Resources/*.png` | Revit Add-in | Standalone Core Innovation Executive HTML Dashboard |
| [`CheckModelHealthRoute.cs`](src/RevitMcpBridge/Routes/CheckModelHealthRoute.cs) | Revit Add-in | `POST /tools/check-model-health` HTTP route |
| [`CheckModelHealthTool.cs`](src/RevitMcpServer/Tools/CheckModelHealthTool.cs) | MCP Server | `[McpServerTool]` definition for AI clients |

---

## Credits & Brand Notice

Developed by **Core Innovation — Grupo Hermosillo** as an open educational companion to our [Autodesk University 2026 class](https://www.autodesk.com/autodesk-university/class/Industrialized-Revit-How-We-Turned-Tilt-Up-and-Precast-into-a-Productized-Delivery-System-2026) and upcoming Autodesk DevCon sessions.
Source code is shared under the [MIT License](LICENSE); Grupo Hermosillo and Core Innovation logos and brand marks remain the property of Grupo Hermosillo.
