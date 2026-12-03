using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

var builder = Host.CreateApplicationBuilder(args);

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

var app = builder.Build();
app.Run();
