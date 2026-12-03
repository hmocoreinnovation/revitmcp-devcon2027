using Autodesk.Revit.UI;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RevitMcpBridge;

public class RevitRequestHandler : IExternalEventHandler
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    private const uint WM_NULL = 0x0000;
    private const uint WM_MOUSEMOVE = 0x0200;

    private readonly ConcurrentQueue<Action<UIApplication>> _queue = new();
    private IntPtr _revitMainWindowHandle = IntPtr.Zero;

    public bool HasPending => !_queue.IsEmpty;

    public void Enqueue(Action<UIApplication> action)
    {
        _queue.Enqueue(action);
        WakeRevitUiThread();
    }

    /// <summary>
    /// Wakes Revit's Win32 UI message loop even when Revit is in the background behind an AI client window,
    /// ensuring ExternalEvent and Idling handlers fire immediately without waiting for mouse movement over Revit.
    /// </summary>
    public void WakeRevitUiThread()
    {
        try
        {
            if (_revitMainWindowHandle == IntPtr.Zero)
            {
                try { _revitMainWindowHandle = Process.GetCurrentProcess().MainWindowHandle; } catch { }
            }

            if (_revitMainWindowHandle != IntPtr.Zero)
            {
                PostMessage(_revitMainWindowHandle, WM_NULL, IntPtr.Zero, IntPtr.Zero);
                PostMessage(_revitMainWindowHandle, WM_MOUSEMOVE, IntPtr.Zero, IntPtr.Zero);
            }
        }
        catch { }
    }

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

    public string GetName() => "RevitMcpBridge.RequestHandler";
}
