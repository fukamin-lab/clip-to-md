using MdSave.Capture;
using MdSave.Clipboard;
using MdSave.Hotkey;

namespace MdSpike;

/// <summary>
/// Technical spike for the clipboard capture/restore pipeline (condition 4).
/// Drives the production SelectionCaptureService against self-owned target
/// windows. Focus is stolen briefly while scenarios run.
/// </summary>
internal static class Program
{
    private static int _pass;
    private static int _fail;

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        var scenarios = args.Length > 0 ? args : new[]
        {
            "orig_text_selection_same",
            "orig_image_dib",
            "orig_hdrop_files",
            "no_selection_with_text_orig",
            "hotkey_long_press",
            "rapid_repress_during_capture",
            "repress_while_mini_open",
            "ctrl_shift_m_hotkey",
        };

        foreach (var name in scenarios)
        {
            try
            {
                SpikeScenarios.Run(name, Report);
            }
            catch (Exception ex)
            {
                Report(name, false, $"exception: {ex.GetType().Name}: {ex.Message}");
            }
        }

        Console.WriteLine($"RESULT: {_pass} passed / {_fail} failed");
        return _fail == 0 ? 0 : 1;
    }

    private static void Report(string scenario, bool ok, string detail)
    {
        if (ok) { _pass++; } else { _fail++; }
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} | {scenario} | {detail}");
    }
}

/// <summary>Shared infrastructure for scenarios.</summary>
internal sealed class SpikeHost : IDisposable
{
    public TargetWindow? Target;
    public SelectionCaptureService Service = null!;
    public HotkeyManager Hotkeys = null!;

    public CaptureResult? SuccessResult;
    public string? FailureMessage;
    public bool FocusRequested;

    public void ResetEvents()
    {
        SuccessResult = null;
        FailureMessage = null;
        FocusRequested = false;
    }

    public void PumpUntil(Func<bool> done, TimeSpan timeout)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && sw.Elapsed < timeout)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
    }

    public void Dispose()
    {
        Service.Dispose();
        Hotkeys.Dispose();
        Target?.Dispose();
    }
}

internal sealed class TargetWindow : Form
{
    public readonly TextBox Box;

    public TargetWindow(string text, bool editable)
    {
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(40, 40);
        Size = new Size(420, 120);
        Opacity = 0.01; // nearly invisible but focusable

        Box = new TextBox
        {
            Multiline = true,
            Dock = DockStyle.Fill,
            Text = text,
            ReadOnly = !editable,
        };
        Controls.Add(Box);
    }

    private static uint CurrentThreadId() => NativeMethods.GetCurrentThreadId();

    /// <summary>Forces this window to the foreground even from a background process.</summary>
    public void ForceForeground()
    {
        IntPtr fore = MdSave.Clipboard.NativeMethods.GetForegroundWindow();
        uint foreThread = MdSave.Clipboard.NativeMethods.GetWindowThreadProcessId(fore, out _);
        uint me = CurrentThreadId();
        bool attached = false;
        if (foreThread != 0 && foreThread != me)
        {
            attached = AttachThreadInput(me, foreThread, true);
        }
        try
        {
            _ = SetForegroundWindow(Handle);
            _ = BringWindowToTop(Handle);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(me, foreThread, false);
            }
        }
        _ = SetFocus(Box.Handle);
    }

    public void SelectAll()
    {
        Box.SelectAll();
        ForceForeground();
    }

    public void FocusPlain() => ForceForeground();

    public bool IsForeground =>
        MdSave.Clipboard.NativeMethods.GetForegroundWindow() == Handle;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);
}
