<a id="readme-top"></a>
<div align="center">

<picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/media/banner.jpg"><img src="docs/media/banner.webp" alt="Revit MCP — BIM Model Health & Template Compliance Tool. Open Demo & Drop-In MCP Tool by Grupo Hermosillo, Core Innovation." width="100%"></picture>

<p><strong>Grupo Hermosillo · Core Innovation</strong> — Open Demo & Drop-In MCP Tool</p>

<a href="#quick-start-running-the-standalone-demo"><img src="docs/media/readme/btn-demo.png" alt="Run the demo" height="44"></a>&nbsp;&nbsp;<a href="https://www.autodesk.com/autodesk-university/class/Industrialized-Revit-How-We-Turned-Tilt-Up-and-Precast-into-a-Productized-Delivery-System-2026"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/media/readme/btn-au-dark.png"><img src="docs/media/readme/btn-au-light.png" alt="Watch Part 1: AU 2026 class" height="44"></picture></a>

<p>
  <a href="https://www.autodesk.com/autodesk-university/class/Industrialized-Revit-How-We-Turned-Tilt-Up-and-Precast-into-a-Productized-Delivery-System-2026"><strong>Watch Part 1: Autodesk University 2026 Class</strong></a>
  &nbsp;·&nbsp;
  <a href="#quick-start-running-the-standalone-demo"><strong>Run the Demo</strong></a>
  &nbsp;·&nbsp;
  <a href="docs/INTEGRATE_INTO_YOUR_MCP.md"><strong>Add to Your Own MCP</strong></a>
  &nbsp;·&nbsp;
  <a href="samples/Sample_ModelHealth_Dashboard.html"><strong>Sample HTML Dashboard</strong></a>
</p>

[How it works](#how-it-works) · [Key code](#key-code) · [Design decisions](#design-decisions) · [Repository](#repository-structure) · [References](#references)

</div>

<table align="center"><tr>
<td align="center" width="20%"><h3>10</h3><sub>TEMPLATE&nbsp;CATEGORIES</sub></td>
<td align="center" width="20%"><h3>4</h3><sub>MCP&nbsp;TOOLS</sub></td>
<td align="center" width="20%"><h3>3</h3><sub>.NET&nbsp;PROJECTS</sub></td>
<td align="center" width="20%"><h3>14</h3><sub>SOURCE&nbsp;FILES</sub></td>
<td align="center" width="20%"><h3>2,772</h3><sub>LINES&nbsp;OF&nbsp;C#</sub></td>
</tr></table>

## Context: Part 2 of Our Autodesk University 2026 Session

> **Recommended Pre-Watch / Context:**
> During our Autodesk University 2026 class, we introduced how **Model Context Protocol (MCP)** connects AI assistants directly to standardized BIM delivery workflows. This repository serves as the **hands-on continuation (Part 2)** of that session—releasing a functional, self-contained **Model Health & Template Compliance Tool (`check_model_health`)** that you can test as a live demo or incorporate directly into your own Revit MCP server.
>
> **[Industrialized Revit: How We Turned Tilt-Up and Precast into a Productized Delivery System (AU 2026)](https://www.autodesk.com/autodesk-university/class/Industrialized-Revit-How-We-Turned-Tilt-Up-and-Precast-into-a-Productized-Delivery-System-2026)**

In a productized BIM environment, automated geometry and shop-drawing pipelines depend on strict adherence to template standards. Pasted CAD styles, ad-hoc text/dimension types, in-place families, and unresolved warnings degrade downstream automation. The **`check_model_health`** MCP tool lets any AI assistant audit an active Revit model in seconds and generate a two-sheet **Core Innovation Executive HTML Dashboard**.

- **Stack:** C# on .NET 8: a Revit 2026 add-in (Revit API through the `Nice3point.Revit.Api` packages) and an MCP server on the official `ModelContextProtocol` C# SDK
- **Sample data:** a pre-rendered dashboard and a synthetic template baseline in [`samples/`](samples/); no proprietary `.rte` files

## Demo

<p align="center"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/media/poster.jpg"><img src="docs/media/preview.webp" alt="The sample Model Health dashboard: the first sheet with the 84/100 health score, then the category breakdown, the out-of-template table filtered to Line Styles and then Families, and the switch to Night Mode." width="100%"></picture></p>

<sub>Recorded from <a href="samples/Sample_ModelHealth_Dashboard.html"><code>samples/Sample_ModelHealth_Dashboard.html</code></a>, the pre-rendered dashboard in this repository (a demo model against the synthetic baseline): the first sheet, the category breakdown, the out-of-template table filtered to Line Styles and then Families, and Night Mode.</sub>

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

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

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

## How it works

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/media/diagram-dark.png"><img src="docs/media/diagram-light.png" alt="How it works: AI client (Claude Desktop, Cursor, VS Code GitHub Copilot or any MCP client), then MCP server (the check_model_health tool over stdio, .NET 8), then HTTP bridge (a local HTTP endpoint inside the Revit add-in), then Revit 2026 API (the audit runs on Revit's own thread: 10 template categories and model hygiene), then the Executive HTML dashboard, plus the structured JSON the assistant answers from." width="100%"></picture>

The same audit also runs without an assistant: **Revit MCP** tab → **Core Innovation** panel → **Model Health Check**.

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

## Repository Structure

<details>
<summary>Folder tree</summary>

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

</details>

| File | Project | Lines | Role |
| --- | --- | --: | --- |
| [`Program.cs`](src/RevitMcpServer/Program.cs) | RevitMcpServer | 28 | MCP host over stdio; registers every tool in the assembly. |
| [`CheckModelHealthTool.cs`](src/RevitMcpServer/Tools/CheckModelHealthTool.cs) | RevitMcpServer | 73 | The `check_model_health` tool: forwards the request to the bridge and returns its JSON. |
| [`RevitTools.cs`](src/RevitMcpServer/RevitTools.cs) | RevitMcpServer | 43 | Connectivity tools: `ping`, `revit_ping` and `get_revit_info`. |
| [`CheckModelHealthDtos.cs`](src/RevitMcpContracts/Dtos/CheckModelHealthDtos.cs) | RevitMcpContracts | 86 | Request and response DTOs shared by the server and the add-in. |
| [`Routes.cs`](src/RevitMcpContracts/Routes.cs) | RevitMcpContracts | 6 | The shared route, `/tools/check-model-health`. |
| [`App.cs`](src/RevitMcpBridge/App.cs) | RevitMcpBridge | 140 | Add-in startup: the Revit MCP ribbon tab, the request queue and the HTTP bridge. |
| [`HttpBridgeServer.cs`](src/RevitMcpBridge/HttpBridgeServer.cs) | RevitMcpBridge | 154 | The local HTTP listener: `/health`, `/ping`, `/revit/info` and the model health route. |
| [`HttpJson.cs`](src/RevitMcpBridge/HttpJson.cs) | RevitMcpBridge | 73 | JSON read and write helpers for the bridge. |
| [`RevitRequestHandler.cs`](src/RevitMcpBridge/RevitRequestHandler.cs) | RevitMcpBridge | 65 | Queues requests for Revit's API thread and wakes Revit's UI loop. |
| [`CheckModelHealthRoute.cs`](src/RevitMcpBridge/Routes/CheckModelHealthRoute.cs) | RevitMcpBridge | 70 | `POST /tools/check-model-health`: runs the audit on the active document. |
| [`ModelHealthCheckHandler.cs`](src/RevitMcpBridge/Handlers/ModelHealthCheckHandler.cs) | RevitMcpBridge | 180 | Warnings, CAD, rooms, views, health score and recommendations. |
| [`TemplateBaselineAuditService.cs`](src/RevitMcpBridge/Handlers/TemplateBaselineAuditService.cs) | RevitMcpBridge | 661 | `.rte` / JSON baseline discovery, caching and the 10-category audit. |
| [`ModelHealthHtmlReportGenerator.cs`](src/RevitMcpBridge/Handlers/ModelHealthHtmlReportGenerator.cs) | RevitMcpBridge | 1,158 | The standalone Core Innovation Executive HTML Dashboard. |
| [`RunModelHealthCommand.cs`](src/RevitMcpBridge/Commands/RunModelHealthCommand.cs) | RevitMcpBridge | 35 | The **Model Health Check** ribbon button. |

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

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

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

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

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

## Key code

From the files above:

<details>
<summary><b>The MCP server keeps stdout for JSON-RPC and serves every tool in the assembly over stdio.</b> <code>Program.cs</code>, lines 9-25</summary>

```csharp
// MCP stdio requirement: keep STDOUT strictly clean for JSON-RPC frames
builder.Logging.ClearProviders();

Console.Error.WriteLine("RevitMcpServer (Health Check Demo) STARTED");

string bridgeUrl = Environment.GetEnvironmentVariable("REVIT_MCP_BRIDGE_URL") ?? "http://localhost:5055/";
if (!bridgeUrl.EndsWith("/")) bridgeUrl += "/";

builder.Services.AddHttpClient("revit", client =>
{
    client.BaseAddress = new Uri(bridgeUrl);
});

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly(Assembly.GetExecutingAssembly());
```

[View lines 9-25 on GitHub](src/RevitMcpServer/Program.cs#L9-L25)

</details>

<details>
<summary><b>Queued requests run on Revit's own API thread.</b> <code>RevitRequestHandler.cs</code>, lines 50-62</summary>

```csharp
public void Execute(UIApplication app)
{
    if (_revitMainWindowHandle == IntPtr.Zero && app != null)
    {
        try { _revitMainWindowHandle = app.MainWindowHandle; } catch { }
    }

    while (_queue.TryDequeue(out var action))
    {
        try { action(app!); }
        catch (Exception ex) { TaskDialog.Show("RevitMcpBridge Error", ex.ToString()); }
    }
}
```

[View lines 50-62 on GitHub](src/RevitMcpBridge/RevitRequestHandler.cs#L50-L62)

</details>

<details>
<summary><b>The health score starts at 100 and each issue takes a capped penalty.</b> <code>ModelHealthCheckHandler.cs</code>, lines 114-124</summary>

```csharp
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
```

[View lines 114-124 on GitHub](src/RevitMcpBridge/Handlers/ModelHealthCheckHandler.cs#L114-L124)

</details>

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

## Design decisions

- **Two processes, one contract.** The MCP server and the Revit add-in share their request and response types in `RevitMcpContracts`; the server reaches the add-in over HTTP at `http://localhost:5055/`, or at `REVIT_MCP_BRIDGE_URL`. [`Program.cs`](src/RevitMcpServer/Program.cs) · [`CheckModelHealthDtos.cs`](src/RevitMcpContracts/Dtos/CheckModelHealthDtos.cs)
- **A clean stdout.** Logging providers are cleared and status goes to stderr, so stdout carries only MCP's JSON-RPC frames. [`Program.cs`](src/RevitMcpServer/Program.cs)
- **Revit's thread, even in the background.** Each request is queued and run on Revit's API thread by an ExternalEvent or the Idling handler; the add-in also posts a Windows message to wake Revit's UI loop, so a request runs while the AI client's window has focus. [`RevitRequestHandler.cs`](src/RevitMcpBridge/RevitRequestHandler.cs) · [`App.cs`](src/RevitMcpBridge/App.cs)
- **A score with capped penalties.** From 100: warnings cost up to 30, out-of-template types up to 25, imported CAD up to 20, in-place families and unplaced rooms up to 15 each, and 10 more when most views sit off sheets. Grades: Excellent from 90, Good from 75, Fair from 55. [`ModelHealthCheckHandler.cs`](src/RevitMcpBridge/Handlers/ModelHealthCheckHandler.cs)
- **Errors come back as data.** If the bridge is unreachable or returns an error, the tool answers `Ok = false` with the reason, so the assistant can explain it instead of failing. [`CheckModelHealthTool.cs`](src/RevitMcpServer/Tools/CheckModelHealthTool.cs)

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

## Screenshots

<table>
<tr>
<td width="50%" valign="top"><img src="docs/media/readme/fig-1.jpg" alt="The first dashboard sheet in Light Mode: health score gauge at 84 percent, compliance index bar and results by template category." width="100%"><br><sub><b>Fig. 1</b> The first sheet: health score, compliance index and results by template category.</sub></td>
<td width="50%" valign="top"><img src="docs/media/readme/fig-2.jpg" alt="The second sheet in Night Mode: a donut of 109 types by category and bars of types and out-of-template counts per category." width="100%"><br><sub><b>Fig. 2</b> The second sheet in Night Mode: type distribution and out-of-template counts by category.</sub></td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/media/readme/fig-3.jpg" alt="Hygiene recommendations and the out-of-template table filtered to five Line Styles types, each with its type ID, placed quantity and audit finding." width="100%"><br><sub><b>Fig. 3</b> Recommendations and the out-of-template table, filtered to Line Styles.</sub></td>
<td width="50%" valign="top"><img src="docs/media/readme/fig-4.jpg" alt="The first dashboard sheet in Night Mode." width="100%"><br><sub><b>Fig. 4</b> The first sheet in Night Mode.</sub></td>
</tr>
</table>

<sub>All four from <code>samples/Sample_ModelHealth_Dashboard.html</code>: a demo model against the synthetic baseline.</sub>

<div align="right"><sub><a href="#readme-top">Back to top</a></sub></div>

## References

1. [Model Context Protocol: introduction](https://modelcontextprotocol.io/docs/getting-started/intro), modelcontextprotocol.io
2. [Model Context Protocol specification (2025-06-18)](https://modelcontextprotocol.io/specification/2025-06-18), modelcontextprotocol.io
3. [The official C# SDK for MCP servers and clients](https://github.com/modelcontextprotocol/csharp-sdk), GitHub
4. [Revit 2026 API reference](https://www.revitapidocs.com/2026/), revitapidocs.com
5. [Nice3point Revit API packages](https://github.com/Nice3point/RevitApi), GitHub
6. [HttpListener class](https://learn.microsoft.com/en-us/dotnet/api/system.net.httplistener), Microsoft Learn

## Related classes

<table>
<tr>
<td width="50%" valign="top"><a href="https://github.com/hmocoreinnovation/qaqc-devcon2027"><img src="docs/media/readme/related-qaqc.jpg" alt="AI Plan Scan — Vector PDF Architectural Revision Comparator" width="100%"></a><br><b><a href="https://github.com/hmocoreinnovation/qaqc-devcon2027">AI Plan Scan — Vector PDF Architectural Revision Comparator</a></b><br><sub><a href="https://github.com/hmocoreinnovation/qaqc-devcon2027">Code on GitHub</a></sub></td>
<td width="50%" valign="top"><a href="https://github.com/hmocoreinnovation/formamcp-devcon2027"><img src="docs/media/readme/related-formamcp.jpg" alt="Implementing an MCP for Autodesk FORMA: Automating users’ requests in seconds." width="100%"></a><br><b><a href="https://github.com/hmocoreinnovation/formamcp-devcon2027">Implementing an MCP for Autodesk FORMA: Automating users’ requests in seconds.</a></b><br><sub><a href="https://github.com/hmocoreinnovation/formamcp-devcon2027">Code on GitHub</a></sub></td>
</tr>
<tr>
<td width="50%" valign="top"><a href="https://formaspatialgraph-devcon2027.pages.dev"><img src="docs/media/readme/related-formasptialgraph.jpg" alt="Spot Red Flags in Autodesk Forma with 2D and 3D Activity Embeddings" width="100%"></a><br><b><a href="https://formaspatialgraph-devcon2027.pages.dev">Spot Red Flags in Autodesk Forma with 2D and 3D Activity Embeddings</a></b><br><sub><a href="https://github.com/hmocoreinnovation/formasptialgraph-devcon2027">Code on GitHub</a></sub></td>
<td width="50%" valign="top"><a href="https://immersiveviewer-devcon2027.pages.dev"><img src="docs/media/readme/related-immersiveviewer.jpg" alt="Immersive Viewer: Create Forma Issues Inside Unreal Engine with the Model Coordination API" width="100%"></a><br><b><a href="https://immersiveviewer-devcon2027.pages.dev">Immersive Viewer: Create Forma Issues Inside Unreal Engine with the Model Coordination API</a></b><br><sub><a href="https://github.com/hmocoreinnovation/immersiveviewer-devcon2027">Code on GitHub</a></sub></td>
</tr>
<tr>
<td width="50%" valign="top"><a href="https://formasequence-devcon2027.pages.dev"><img src="docs/media/readme/related-formasequence.jpg" alt="Forma Sequence: Build Your Construction Sequence in Revit. Play It Back with APS." width="100%"></a><br><b><a href="https://formasequence-devcon2027.pages.dev">Forma Sequence: Build Your Construction Sequence in Revit. Play It Back with APS.</a></b><br><sub><a href="https://github.com/hmocoreinnovation/formasequence-devcon2027">Code on GitHub</a></sub></td>
<td width="50%"></td>
</tr>
</table>

## Credits & Brand Notice

<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/logo_core_dark.png">
    <source media="(prefers-color-scheme: light)" srcset="docs/assets/logo_core_light.png">
    <img alt="Grupo Hermosillo — Core Innovation" src="docs/assets/logo_core_light.png" height="64">
  </picture>
</div>

Developed by **Core Innovation — Grupo Hermosillo** as an open educational companion to our [Autodesk University 2026 class](https://www.autodesk.com/autodesk-university/class/Industrialized-Revit-How-We-Turned-Tilt-Up-and-Precast-into-a-Productized-Delivery-System-2026) and upcoming Autodesk DevCon sessions.
Source code is shared under the [MIT License](LICENSE); Grupo Hermosillo and Core Innovation logos and brand marks remain the property of Grupo Hermosillo.
