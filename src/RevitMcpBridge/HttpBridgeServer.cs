using Autodesk.Revit.UI;
using RevitMcpBridge.Routes;
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RevitMcpBridge;

public sealed class HttpBridgeServer
{
    private readonly HttpListener _listener = new();
    private readonly RevitRequestHandler _handler;
    private readonly ExternalEvent _externalEvent;

    public HttpBridgeServer(string prefix, RevitRequestHandler handler, ExternalEvent externalEvent)
    {
        _listener.Prefixes.Add(prefix); // Default: "http://localhost:5055/"
        _handler = handler;
        _externalEvent = externalEvent;
    }

    public async Task RunAsync(CancellationToken token)
    {
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                _listener.Start();
                break;
            }
            catch when (attempt < 5 && !token.IsCancellationRequested)
            {
                await Task.Delay(300, token);
            }
        }

        while (!token.IsCancellationRequested)
        {
            HttpListenerContext ctx;
            try { ctx = await _listener.GetContextAsync(); }
            catch when (token.IsCancellationRequested) { break; }

            _ = Task.Run(() => HandleAsync(ctx), token);
        }

        _listener.Stop();
    }

    private async Task HandleAsync(HttpListenerContext ctx)
    {
        var req = ctx.Request;
        var res = ctx.Response;

        try
        {
            // GET /health
            if (req.HttpMethod == "GET" &&
                req.Url?.AbsolutePath.Equals("/health", StringComparison.OrdinalIgnoreCase) == true)
            {
                res.StatusCode = 200;
                res.ContentType = "text/plain";
                using var writer = new StreamWriter(res.OutputStream);
                await writer.WriteAsync("OK");
                return;
            }

            // GET /ping
            if (req.HttpMethod == "GET" && req.Url?.AbsolutePath == "/ping")
            {
                await WriteJsonAsync(res, new { ok = true, message = "RevitMcpBridge (Health Check Demo) alive" });
                return;
            }

            // GET /revit/info
            if (req.HttpMethod == "GET" && req.Url?.AbsolutePath == "/revit/info")
            {
                var tcs = new TaskCompletionSource<object>();

                _handler.Enqueue(uiapp =>
                {
                    try
                    {
                        var uidoc = uiapp.ActiveUIDocument;
                        var doc = uidoc?.Document;

                        if (doc == null)
                        {
                            tcs.TrySetResult(new { ok = false, error = "No active document" });
                            return;
                        }

                        var viewName = uidoc?.ActiveView?.Name ?? "(no active view)";

                        tcs.TrySetResult(new
                        {
                            ok = true,
                            docTitle = doc.Title,
                            revitVersion = doc.Application?.VersionName,
                            activeView = viewName
                        });
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetResult(new { ok = false, error = ex.Message });
                    }
                });

                _externalEvent.Raise();

                var payload = await tcs.Task;
                await WriteJsonAsync(res, payload);
                return;
            }

            // POST /tools/check-model-health
            if (await CheckModelHealthRoute.TryHandleAsync(req, res, _handler, _externalEvent))
                return;

            // Default: 404
            res.StatusCode = 404;
            await WriteJsonAsync(res, new { ok = false, error = "Route not found", path = req.Url?.AbsolutePath });
        }
        catch (Exception ex)
        {
            res.StatusCode = 500;
            try
            {
                await WriteJsonAsync(res, new { ok = false, error = ex.Message });
            }
            catch { }
        }
        finally
        {
            try { res.OutputStream.Close(); } catch { }
            try { res.Close(); } catch { }
        }
    }

    private static async Task WriteJsonAsync(HttpListenerResponse res, object obj)
    {
        var json = JsonSerializer.Serialize(obj);
        var bytes = Encoding.UTF8.GetBytes(json);

        res.ContentType = "application/json";
        res.ContentEncoding = Encoding.UTF8;
        res.ContentLength64 = bytes.Length;

        await res.OutputStream.WriteAsync(bytes, 0, bytes.Length);
    }
}
