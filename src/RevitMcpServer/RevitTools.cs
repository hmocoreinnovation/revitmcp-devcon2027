using ModelContextProtocol.Server;
using System;
using System.ComponentModel;
using System.Net.Http;
using System.Threading.Tasks;

namespace RevitMcpServer;

[McpServerToolType]
public static class RevitTools
{
    [McpServerTool, Description("Simple connectivity check. Returns pong with timestamp to verify the MCP server process is running.")]
    public static string ping()
        => $"pong @ {DateTime.Now:O}";

    [McpServerTool, Description("Tests connectivity between the MCP server and the RevitMcpBridge add-in running inside Autodesk Revit.")]
    public static async Task<string> revit_ping(IHttpClientFactory httpClientFactory)
    {
        try
        {
            var http = httpClientFactory.CreateClient("revit");
            return await http.GetStringAsync("/ping");
        }
        catch (Exception ex)
        {
            return $"{{\"ok\":false,\"error\":\"Revit bridge not reachable at localhost:5055. Make sure Revit is open with RevitMcpBridge loaded: {ex.Message}\"}}";
        }
    }

    [McpServerTool, Description("Returns basic metadata for the currently open Revit document (docTitle, revitVersion, activeView).")]
    public static async Task<string> get_revit_info(IHttpClientFactory httpClientFactory)
    {
        try
        {
            var http = httpClientFactory.CreateClient("revit");
            return await http.GetStringAsync("/revit/info");
        }
        catch (Exception ex)
        {
            return $"{{\"ok\":false,\"error\":\"Failed to query /revit/info: {ex.Message}\"}}";
        }
    }
}
