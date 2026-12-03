# Incorporating the Health Check Tool into Your Own Revit MCP

Already have your own Revit Model Context Protocol (MCP) server and Revit Add-in? We designed the **Health Check Tool** (`check_model_health`) to be modular and drop-in ready so you can incorporate it into an existing **C#**, **Python**, or **TypeScript / Node.js** MCP stack in minutes.

---

## Architecture Overview

```mermaid
flowchart LR
    AI["AI Client<br/>(Claude / Cursor / VS Code)"] <-->|"MCP (stdio)"| MCP["Your MCP Server<br/>CheckModelHealthTool"]
    MCP <-->|"HTTP POST JSON<br/>localhost:5055/tools/check-model-health"| BRIDGE["Your Revit Add-in<br/>ModelHealthCheckHandler"]
    BRIDGE -->|"Revit API + .rte Audit"| DOC["Active Revit Document"]
    BRIDGE -->|"Generates & Opens"| HTML["Executive HTML Dashboard<br/>(Core Innovation Style)"]
```

---

## Option A: Drop-in Integration for C# Revit MCP Projects

If your MCP architecture follows the standard 3-layer C# pattern (**Shared Contracts** + **Revit Add-in Bridge** + **MCP Stdio Server**), copy only these self-contained files into your solution:

### 1. Copy Shared DTOs (`RevitMcpContracts`)
Copy into your shared contracts or models project:
- `src/RevitMcpContracts/Dtos/CheckModelHealthDtos.cs`
- Add the route constant to your `Routes.cs`:
  ```csharp
  public const string CheckModelHealth = "/tools/check-model-health";
  ```

### 2. Copy the Revit Add-in Audit Engine & HTML Generator (`RevitMcpBridge`)
Copy these three handler files and four embedded brand resources into your Revit Add-in project:
- `src/RevitMcpBridge/Handlers/ModelHealthCheckHandler.cs`
- `src/RevitMcpBridge/Handlers/TemplateBaselineAuditService.cs`
- `src/RevitMcpBridge/Handlers/ModelHealthHtmlReportGenerator.cs`
- `src/RevitMcpBridge/Resources/logo_core_light.png`
- `src/RevitMcpBridge/Resources/logo_core_dark.png`
- `src/RevitMcpBridge/Resources/logo_h_light.png`
- `src/RevitMcpBridge/Resources/logo_h_dark.png`

Then register the PNGs as `<EmbeddedResource>` in your Revit Add-in `.csproj` so the generated HTML report remains 100% self-contained (offline Base64 data URIs):

```xml
<ItemGroup>
  <EmbeddedResource Include="Resources\logo_h_light.png" />
  <EmbeddedResource Include="Resources\logo_h_dark.png" />
  <EmbeddedResource Include="Resources\logo_core_light.png" />
  <EmbeddedResource Include="Resources\logo_core_dark.png" />
</ItemGroup>
```

> **Note on Namespace for Embedded Logos:** `ModelHealthHtmlReportGenerator.cs` resolves embedded PNGs via `RevitMcpBridge.Resources.<filename>`. If your Revit Add-in uses a different default `<RootNamespace>`, either keep `<LogicalName>RevitMcpBridge.Resources.%(Filename)%(Extension)</LogicalName>` on each `<EmbeddedResource>` item or update line 92 of `ModelHealthHtmlReportGenerator.cs` to match your assembly's root namespace.

### 3. Wire Up Your Revit Bridge Dispatch / Route
- If your add-in uses `HttpListener` + `ExternalEvent` (like this repo), copy `src/RevitMcpBridge/Routes/CheckModelHealthRoute.cs` and add one line to your request router:
  ```csharp
  if (await CheckModelHealthRoute.TryHandleAsync(req, res, _handler, _externalEvent))
      return;
  ```
- If your add-in uses a different transport (WebSockets, Named Pipes, gRPC, or custom `ExternalEvent` command switch), simply invoke the handler directly inside your Revit UI thread callback (`UIApplication` / `Document`):
  ```csharp
  CheckModelHealthResponse result = ModelHealthCheckHandler.ExecuteCheckModelHealth(doc, request);
  ```

### 4. Register the Tool in Your C# MCP Server (`RevitMcpServer`)
Copy `src/RevitMcpServer/Tools/CheckModelHealthTool.cs` into your MCP server project.
Because `Program.cs` uses `.WithToolsFromAssembly(Assembly.GetExecutingAssembly())` from the official `ModelContextProtocol` NuGet package, `[McpServerToolType]` automatically discovers and exposes `CheckModelHealth` to any MCP client!

---

## Option B: Calling from a Python or TypeScript MCP Server

If your MCP server is written in **Python** (`FastMCP`) or **TypeScript** (`@modelcontextprotocol/sdk`), you can load the `RevitMcpBridge` add-in inside Revit and expose `check_model_health` in your MCP server with a simple HTTP `POST` to `http://localhost:5055/tools/check-model-health`:

### Python (`FastMCP`) Snippet
```python
import httpx
from mcp.server.fastmcp import FastMCP

mcp = FastMCP("my-revit-mcp")

@mcp.tool()
async def check_model_health(
    template_path: str | None = None,
    template_prefix: str = "HMO_",
    generate_html_report: bool = True,
    open_html_in_browser: bool = True,
) -> dict:
    """Runs the BIM Model Health & Template Compliance audit in Revit and opens the HTML dashboard."""
    payload = {
        "templatePath": template_path,
        "templatePrefix": template_prefix,
        "generateHtmlReport": generate_html_report,
        "openHtmlInBrowser": open_html_in_browser,
    }
    async with httpx.AsyncClient(timeout=120.0) as client:
        resp = await client.post("http://localhost:5055/tools/check-model-health", json=payload)
        resp.raise_for_status()
        return resp.json()
```

---

## Using Your Own Company Template (`.rte`) Safely

1. **Never commit proprietary `.rte` or `.rvt` files to Git.** This repository's `.gitignore` blocks `*.rte`, `*.rvt`, `*.rfa`, and cached baseline files by default.
2. **Automatic Discovery via `Revit.ini`:** When `templatePath` is omitted, `TemplateBaselineAuditService` reads your local `%APPDATA%\Autodesk\Revit\Autodesk Revit <Year>\Revit.ini` (`DefaultTemplate=`) and prioritizes your custom company `.rte` automatically.
3. **Explicit Local Path:** You can also ask your AI assistant:
   > *"Run a model health check comparing this model against `C:\BIM_Standards\MyCompany_2026.rte`"*
4. **Local Baseline Caching:** On the first run against a `.rte` file, the service opens the `.rte` silently in the background, extracts only type/style/parameter names into `%APPDATA%\RevitMcpBridge\template_baselines\<TemplateName>.json`, and closes the `.rte`. Subsequent audits complete in milliseconds—even when disconnected from your office network.
