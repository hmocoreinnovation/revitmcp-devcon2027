using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace RevitMcpBridge;

internal static class HttpJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static void Ok(HttpListenerResponse res, object payload)
        => Write(res, 200, payload);

    public static void BadRequest(HttpListenerResponse res, object payload)
        => Write(res, 400, payload);

    public static void NotFound(HttpListenerResponse res, object payload)
        => Write(res, 404, payload);

    public static void Error(HttpListenerResponse res, object payload)
        => Write(res, 500, payload);

    public static void Write(HttpListenerResponse res, int statusCode, object payload)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload, Options);
            var bytes = Encoding.UTF8.GetBytes(json);

            res.StatusCode = statusCode;
            res.ContentType = "application/json; charset=utf-8";
            res.ContentEncoding = Encoding.UTF8;
            res.ContentLength64 = bytes.Length;

            using var output = res.OutputStream;
            output.Write(bytes, 0, bytes.Length);
        }
        catch (Exception ex)
        {
            res.StatusCode = 500;
            res.ContentType = "text/plain; charset=utf-8";
            var bytes = Encoding.UTF8.GetBytes("HttpJson failure: " + ex.Message);
            res.OutputStream.Write(bytes, 0, bytes.Length);
        }
    }

    public static async Task<T?> ReadJsonAsync<T>(HttpListenerRequest req)
    {
        if (req == null || !req.HasEntityBody) return default;

        var enc = req.ContentEncoding ?? Encoding.UTF8;
        using var reader = new StreamReader(req.InputStream, enc);
        var body = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(body)) return default;

        return JsonSerializer.Deserialize<T>(body, Options);
    }

    public static Task WriteJsonAsync(HttpListenerResponse res, object payload, int statusCode = 200)
    {
        Write(res, statusCode, payload);
        return Task.CompletedTask;
    }
}
