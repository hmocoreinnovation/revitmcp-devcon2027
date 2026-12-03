using ModelContextProtocol.Server;
using RevitMcpContracts;
using RevitMcpContracts.Dtos;
using System;
using System.ComponentModel;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace RevitMcpServer.Tools;

[McpServerToolType]
public static class CheckModelHealthTool
{
    [McpServerTool, Description("Runs a comprehensive BIM model health and template-compliance audit on the active Revit document, and generates an executive graphical HTML dashboard (Hermosillo / Core Innovation style). Automatically detects a configured Revit template (.rte) from Revit.ini (or accepts a custom .rte / .json baseline path) and audits Line Styles, Filled Regions, Text Notes, Dimensions, Tags, Levels, Grids, Project Parameters, Views, and Families for in-template vs. out-of-template/pasted types and element quantities.")]
    public static async Task<CheckModelHealthResponse> CheckModelHealth(
        [Description("Maximum number of grouped warning categories to return. Default: 15.")] int maxWarningGroups = 15,
        [Description("Optional path to a .rte Revit template file or a .json baseline snapshot to compare against. If omitted, auto-detects the template from Revit.ini or uses the demo/cached baseline.")] string? templatePath = null,
        [Description("Template naming prefix used when running in prefix-convention fallback mode. Default: 'HMO_'.")] string templatePrefix = "HMO_",
        [Description("If true, forces re-extracting the template baseline from the .rte file instead of using the cached JSON snapshot. Default: false.")] bool forceReloadTemplateBaseline = false,
        [Description("Maximum number of non-compliant/out-of-template types to list per category. Default: 25.")] int maxOutOfTemplateItemsPerCategory = 25,
        [Description("If true (default), generates an interactive graphical HTML dashboard file in Documents\\RevitMcpExports\\ModelHealth_<Project>.html.")] bool generateHtmlReport = true,
        [Description("If true (default), automatically opens the generated HTML dashboard in the default browser.")] bool openHtmlInBrowser = true,
        [Description("Optional custom file path for the generated HTML report.")] string? htmlOutputPath = null
    )
    {
        string bridgeUrl = Environment.GetEnvironmentVariable("REVIT_MCP_BRIDGE_URL") ?? "http://localhost:5055/";
        if (!bridgeUrl.EndsWith("/")) bridgeUrl += "/";

        using var http = new HttpClient
        {
            BaseAddress = new Uri(bridgeUrl),
            Timeout = TimeSpan.FromSeconds(120)
        };

        var request = new CheckModelHealthRequest
        {
            MaxWarningGroups = maxWarningGroups,
            TemplatePath = templatePath,
            TemplatePrefix = templatePrefix,
            ForceReloadTemplateBaseline = forceReloadTemplateBaseline,
            MaxOutOfTemplateItemsPerCategory = maxOutOfTemplateItemsPerCategory,
            GenerateHtmlReport = generateHtmlReport,
            OpenHtmlInBrowser = openHtmlInBrowser,
            HtmlOutputPath = htmlOutputPath
        };

        try
        {
            var response = await http.PostAsJsonAsync(Routes.CheckModelHealth, request);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                return new CheckModelHealthResponse
                {
                    Ok = false,
                    Error = $"Bridge error {response.StatusCode}: {errorBody}"
                };
            }

            var payload = await response.Content.ReadFromJsonAsync<CheckModelHealthResponse>();
            return payload ?? new CheckModelHealthResponse { Ok = false, Error = "Empty response from bridge." };
        }
        catch (Exception ex)
        {
            return new CheckModelHealthResponse
            {
                Ok = false,
                Error = $"Failed to call Revit MCP bridge at {bridgeUrl}: {ex.Message}"
            };
        }
    }
}
