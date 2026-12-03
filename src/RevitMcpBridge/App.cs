using Autodesk.Revit.UI;
using RevitMcpBridge.Commands;
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RevitMcpBridge;

public class App : IExternalApplication
{
    public const string TAB_NAME = "Revit MCP";
    public const string PANEL_NAME = "Core Innovation";
    private const string LOGO_RESOURCE_NAME = "RevitMcpBridge.Resources.logo_h_light.png";

    private CancellationTokenSource? _cts;
    private HttpBridgeServer? _server;

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            CreateRibbonUi(application);

            _cts = new CancellationTokenSource();

            var handler = new RevitRequestHandler();
            var externalEvent = ExternalEvent.Create(handler);

            // Process queued MCP requests during Revit Idling so requests execute reliably
            // even when Revit is running in the background behind an AI client window.
            application.Idling += (sender, e) =>
            {
                try
                {
                    if (handler.HasPending && sender is UIApplication uiapp)
                    {
                        e.SetRaiseWithoutDelay();
                        handler.Execute(uiapp);
                    }
                }
                catch { }
            };

            string prefix = Environment.GetEnvironmentVariable("REVIT_MCP_BRIDGE_URL") ?? "http://localhost:5055/";
            if (!prefix.EndsWith("/")) prefix += "/";

            _server = new HttpBridgeServer(prefix, handler, externalEvent);
            Task.Run(() => _server.RunAsync(_cts.Token));

            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            TaskDialog.Show("RevitMcpBridge Startup Error", ex.ToString());
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        _cts?.Cancel();
        return Result.Succeeded;
    }

    private static void CreateRibbonUi(UIControlledApplication application)
    {
        try { application.CreateRibbonTab(TAB_NAME); } catch { }

        RibbonPanel panel = application.CreateRibbonPanel(TAB_NAME, PANEL_NAME);
        string assemblyPath = Assembly.GetExecutingAssembly().Location;

        var btnData = new PushButtonData(
            "cmdRunModelHealthCheck",
            "Model Health\nCheck",
            assemblyPath,
            typeof(RunModelHealthCommand).FullName!)
        {
            ToolTip = "Run the Core Innovation BIM Model Health & Template Compliance Audit.",
            LongDescription = "Audits the active Revit model across 10 template categories, warnings, CAD links/imports, " +
                              "in-place families, rooms, and views, and opens the interactive Executive HTML Dashboard.",
            LargeImage = LoadRibbonIcon(32.0),
            Image = LoadRibbonIcon(16.0)
        };

        panel.AddItem(btnData);
    }

    private static BitmapSource? LoadRibbonIcon(double dipSize)
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using Stream? s = asm.GetManifestResourceStream(LOGO_RESOURCE_NAME);
            if (s == null) return null;

            var decoder = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapSource src = decoder.Frames[0];

            const double targetDpi = 384.0;
            int pixelSize = (int)Math.Round(dipSize * (targetDpi / 96.0));
            double pad = dipSize * 0.14;
            double drawBox = dipSize - pad * 2;

            double drawW = drawBox;
            double drawH = drawBox;
            if (src.PixelWidth > 0 && src.PixelHeight > 0)
            {
                if (src.PixelWidth > src.PixelHeight)
                    drawH = drawBox * ((double)src.PixelHeight / src.PixelWidth);
                else
                    drawW = drawBox * ((double)src.PixelWidth / src.PixelHeight);
            }

            double offsetX = (dipSize - drawW) / 2.0;
            double offsetY = (dipSize - drawH) / 2.0;

            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(0, 0, dipSize, dipSize), dipSize * 0.18, dipSize * 0.18);
                dc.DrawImage(src, new Rect(offsetX, offsetY, drawW, drawH));
            }

            var bmp = new RenderTargetBitmap(pixelSize, pixelSize, targetDpi, targetDpi, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
