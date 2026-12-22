using MdSave.Core;
using MdSave.UI;

namespace MdSave;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var captureOnly = args.Any(a => string.Equals(a, "--capture", StringComparison.OrdinalIgnoreCase));
        var settings = SettingsStore.Load();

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
            return;
        }

        try
        {
            Application.Run(new CaptureOnlyContext(settings));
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
