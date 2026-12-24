using System.Diagnostics;
using System.Runtime.InteropServices;
using MdSave.Core;
using MdSave.UI;

namespace MdSave;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var scheduling = NormalizeScheduling();
        AppLog.Write($"main: start args=[{string.Join(" ", args)}] scheduling={scheduling}");
        ApplicationConfiguration.Initialize();

        var captureOnly = args.Any(a => string.Equals(a, "--capture", StringComparison.OrdinalIgnoreCase));
        var settings = SettingsStore.Load();
        AppLog.Write($"main: captureOnly={captureOnly} residentMode={settings.ResidentMode}");

        if (captureOnly)
        {
            RunCaptureOnly(settings);
            return;
        }

        if (settings.ResidentMode)
        {
            RunResident();
            return;
        }

        RunSettings(settings);
    }

    /// <summary>
    /// The resident must answer a global hotkey instantly even while the PC
    /// is busy. When the process is launched from a low-priority parent
    /// (Task Scheduler defaults to BelowNormal) its threads can be starved
    /// for seconds under load; that showed up as a multi-second delay
    /// between capture success and the mini window appearing. Normalize the
    /// scheduling state at startup: AboveNormal priority plus an opt-out of
    /// power throttling (EcoQoS).
    /// </summary>
    private static string NormalizeScheduling()
    {
        var notes = new List<string>();
        try
        {
            using var self = Process.GetCurrentProcess();
            self.PriorityClass = ProcessPriorityClass.AboveNormal;
            notes.Add($"priority={self.PriorityClass}");
        }
        catch (Exception ex)
        {
            notes.Add($"priority-failed={ex.GetType().Name}");
        }

        try
        {
            var state = new PowerThrottlingState
            {
                Version = 1,
                ControlMask = 0x1, // PROCESS_POWER_THROTTLING_EXECUTION_SPEED
                StateMask = 0,
            };
            var ok = SetProcessInformation(GetCurrentProcess(), 4 /* ProcessPowerThrottling */,
                ref state, (uint)Marshal.SizeOf<PowerThrottlingState>());
            notes.Add(ok ? "throttling=off" : $"throttling-failed err={Marshal.GetLastWin32Error()}");
        }
        catch (Exception ex)
        {
            notes.Add($"throttling-failed={ex.GetType().Name}");
        }

        return string.Join(" ", notes);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PowerThrottlingState info, uint size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    private static void RunResident()
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\ClipToMd.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("ClipToMd はすでに起動しています。", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            Application.Run(new AppContext());
        }
        catch (Exception ex)
        {
            MessageBox.Show($"起動に失敗しました:\n{ex.Message}", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void RunCaptureOnly(AppSettings settings)
    {
        // Shares the resident instance mutex: if the resident app (or
        // another capture) is already active, stay out of its way silently.
        using var mutex = new Mutex(initiallyOwned: true, @"Local\ClipToMd.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            AppLog.Write("capture: another instance holds the mutex; exiting silently");
            return;
        }

        try
        {
            AppLog.Write("capture: starting capture-only context");
            Application.Run(new CaptureOnlyContext(settings));
            AppLog.Write("capture: message loop ended");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"起動に失敗しました:\n{ex.Message}", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void RunSettings(AppSettings settings)
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\ClipToMd.Settings", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("ClipToMd の設定はすでに開いています。", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            Application.Run(new ModeSettingsForm(settings));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"起動に失敗しました:\n{ex.Message}", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
