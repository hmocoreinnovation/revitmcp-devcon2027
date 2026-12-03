using Autodesk.Revit.UI;
using RevitMcpBridge.Handlers;
using RevitMcpContracts;
using RevitMcpContracts.Dtos;
using System;
using System.Net;
using System.Threading.Tasks;

namespace RevitMcpBridge.Routes;

public static class CheckModelHealthRoute
{
    public static async Task<bool> TryHandleAsync(
        HttpListenerRequest req,
        HttpListenerResponse res,
        RevitRequestHandler handler,
        ExternalEvent externalEvent)
    {
        var path = req.Url?.AbsolutePath;
        if (string.IsNullOrEmpty(path) ||
            !path.Equals(RevitMcpContracts.Routes.CheckModelHealth, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (req.HttpMethod != "POST")
        {
            HttpJson.BadRequest(res, new { error = "Method not allowed. Use POST." });
            return true;
        }

        try
        {
            var request = await HttpJson.ReadJsonAsync<CheckModelHealthRequest>(req) ?? new CheckModelHealthRequest();
            var tcs = new TaskCompletionSource<CheckModelHealthResponse>();

            handler.Enqueue(uiapp =>
            {
                try
                {
                    var doc = uiapp.ActiveUIDocument?.Document;
                    if (doc == null)
                    {
                        tcs.TrySetResult(new CheckModelHealthResponse
                        {
                            Ok = false,
                            Error = "No active document found in Revit. Open a Revit project (.rvt) and try again."
                        });
                        return;
                    }

                    tcs.TrySetResult(ModelHealthCheckHandler.ExecuteCheckModelHealth(doc, request));
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            });

            externalEvent.Raise();
            HttpJson.Ok(res, await tcs.Task);
            return true;
        }
        catch (Exception ex)
        {
            HttpJson.Error(res, new { error = $"Bridge error: {ex.Message}" });
            return true;
        }
    }
}
