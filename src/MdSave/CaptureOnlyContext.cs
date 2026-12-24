using System.Diagnostics;
using System.Text;
using MdSave.Capture;
using MdSave.Clipboard;
using MdSave.Core;
using MdSave.Hotkey;
using MdSave.UI;

namespace MdSave;

/// <summary>
/// On-demand mode: the process is launched (usually by the Start Menu
/// shortcut key), captures the current selection once, shows the naming
/// mini window, saves, and exits. No tray icon, no hotkey registration,
/// no autostart. The save flow mirrors AppContext; the clipboard
/// listener is registered without a hotkey.
/// </summary>
public sealed class CaptureOnlyContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly HotkeyManager _listener;
    private readonly SelectionCaptureService _capture;
    private readonly IFileNameLimitProvider _fileNameLimitProvider = new VolumeFileNameLimitProvider();

    private MiniWindow? _miniWindow;
    private bool _finished;
    private readonly System.Windows.Forms.Timer _kickoff;

    public CaptureOnlyContext(AppSettings settings)
    {
        _settings = settings;

        var combo = _settings.Hotkey.HasRequiredModifier ? _settings.Hotkey : HotkeyCombo.Default;
        _listener = new HotkeyManager(combo, registerHotkey: false);
        _capture = new SelectionCaptureService();
        _capture.AttachClipboardListener(_listener);
        _capture.Succeeded += OnCaptureSucceeded;
        _capture.Failed += OnCaptureFailed;
        _capture.MiniWindowFocusRequested += () => _miniWindow?.SurfaceAgain();

        // Fire the single capture once the message loop is pumping.
        // The timer is kept in a field: an unrooted local timer can be
        // garbage-collected before it ever fires.
        _kickoff = new System.Windows.Forms.Timer { Interval = 50 };
        _kickoff.Tick += (_, _) =>
        {
            _kickoff.Stop();
            _kickoff.Dispose();
            RecoverForegroundIfShell();
            AppLog.Write("capture-only: kickoff, invoking HandleHotkey");
            _capture.HandleHotkey(IsMiniOpen(), _listener.Current.Modifiers, _listener.Current.VirtualKey);
        };
        _kickoff.Start();
        AppLog.Write($"capture-only: context ready, combo={combo.Display}");
    }

    // When Explorer launches this process from the shortcut key, the
    // taskbar (Shell_TrayWnd) holds the foreground, not the app the user
    // was working in, so a synthetic Ctrl+C would go nowhere (measured
    // 2026-12-24: three copy timeouts with fg=Shell_TrayWnd). Switch back
    // to the previous window with Alt+Tab before capturing.
    private void RecoverForegroundIfShell()
    {
        var fg = NativeMethods.GetForegroundWindow();
        if (fg != IntPtr.Zero && !IsShellWindow(fg))
        {
            return;
        }

        AppLog.Write($"capture-only: foreground is the shell ({ClassNameOf(fg)}); sending Alt+Tab to return to the previous window");
        try
        {
            CopySender.SendAltTab();
        }
        catch (Exception ex)
        {
            AppLog.Write($"capture-only: Alt+Tab send failed: {ex.GetType().Name}: {ex.Message}");
            return;
        }

        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 1000)
        {
            Thread.Sleep(20);
            fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero && !IsShellWindow(fg))
            {
                break;
            }
        }
        AppLog.Write($"capture-only: foreground after Alt+Tab: {ClassNameOf(fg)}");
    }

    private static bool IsShellWindow(IntPtr hwnd)
    {
        string cls = ClassNameOf(hwnd);
        return cls is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW";
    }

    private static string ClassNameOf(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return "none";
        }
        var sb = new StringBuilder(256);
        NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private bool IsMiniOpen() => _miniWindow is { IsDisposed: false } && _miniWindow.Visible;

    private void OnCaptureFailed(string message)
    {
        AppLog.Write($"capture-only: capture failed: {message}");
        ToastWindow.Show(Cursor.Position, message);
        if (!IsMiniOpen())
        {
            // Leave after the toast has had its time on screen.
            var exitTimer = new System.Windows.Forms.Timer { Interval = 2900 };
            exitTimer.Tick += (_, _) =>
            {
                exitTimer.Stop();
                exitTimer.Dispose();
                Finish();
            };
            exitTimer.Start();
        }
    }

    private void OnCaptureSucceeded(CaptureResult result)
    {
        AppLog.Write($"capture-only: capture succeeded, text length={result.SelectedText.Length}");
        CloseMini();

        if (!_capture.LastRestoreOk)
        {
            ToastWindow.Show(result.CursorPosition, "クリップボードの復元に失敗しました");
        }

        var mini = new MiniWindow(result);
        mini.MaximumComponentLengthProvider = GetCurrentFileNameLimit;
        mini.FolderPicker = () =>
        {
            var picked = PickFolderDialog();
            if (picked != null)
            {
                _settings.SaveFolder = picked;
                SettingsStore.Save(_settings);
            }
            return picked;
        };
        mini.SaveRequested = HandleSave;
        mini.FormClosed += (s, _) =>
        {
            if (ReferenceEquals(_miniWindow, s))
            {
                _miniWindow = null;
            }
            Finish();
        };
        _miniWindow = mini;
        mini.Show();
    }

    private static string? PickFolderDialog()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Markdownの保存先フォルダを選択してください",
            ShowNewFolderButton = true,
            UseDescriptionForTitle = true,
        };
        return dlg.ShowDialog() == DialogResult.OK ? dlg.SelectedPath : null;
    }

    // --- Save flow (mirrors AppContext) ---

    private void HandleSave(string rawName)
    {
        var mini = _miniWindow;
        if (mini == null || mini.IsDisposed)
        {
            return;
        }

        if (!SaveService.DirectoryUsable(_settings.SaveFolder))
        {
            var picked = mini.FolderPicker?.Invoke();
            if (picked == null)
            {
                ToastWindow.Show(mini.Captured.CursorPosition, "保存先フォルダが未設定です");
                return;
            }
        }

        var directory = _settings.SaveFolder!;
        var maximumComponentLength = _fileNameLimitProvider.GetMaximumComponentLength(directory);
        mini.RefreshMaximumComponentLength();
        var normalized = NameNormalizer.Normalize(rawName);
        var validationError = NameNormalizer.Validate(normalized, maximumComponentLength);
        if (validationError != null)
        {
            ToastWindow.Show(mini.Captured.CursorPosition, validationError);
            mini.FocusNameInput();
            return;
        }

        var path = Path.Combine(directory, normalized);

        if (!File.Exists(path))
        {
            var outcome = SaveService.SaveNew(directory, normalized, mini.Captured.SelectedText);
            if (outcome.Conflict)
            {
                ShowConflict(mini, directory, normalized);
                return;
            }
            FinishSave(mini, outcome);
            return;
        }

        ShowConflict(mini, directory, normalized);
    }

    private int GetCurrentFileNameLimit()
        => SaveService.DirectoryUsable(_settings.SaveFolder)
            ? _fileNameLimitProvider.GetMaximumComponentLength(_settings.SaveFolder!)
            : VolumeFileNameLimitProvider.FallbackMaximumComponentLength;

    private void ShowConflict(MiniWindow mini, string directory, string normalized)
    {
        var path = Path.Combine(directory, normalized);
        var conflict = ConflictDialog.Show(mini, normalized);
        switch (conflict)
        {
            case ConflictChoice.Replace:
                FinishSave(mini, SaveService.ReplaceExisting(path, mini.Captured.SelectedText));
                break;

            case ConflictChoice.Rename:
                mini.Activate();
                mini.FocusNameInput();
                break;

            case ConflictChoice.KeepBoth:
            {
                var newName = SaveService.ResolveKeepBothName(directory, normalized);
                FinishSave(mini, SaveService.SaveNew(directory, newName, mini.Captured.SelectedText));
                break;
            }

            default: // Cancel: close dialog + mini window, save nothing.
                CloseMini();
                break;
        }
    }

    private void FinishSave(MiniWindow mini, SaveOutcome outcome)
    {
        if (outcome.Success)
        {
            AppLog.Write($"capture-only: saved {outcome.SavedPath}");
            // Silent success: closing the mini window ends the process
            // through its FormClosed handler.
            CloseMini();
            return;
        }
        ToastWindow.Show(mini.Captured.CursorPosition, outcome.Error ?? "保存に失敗しました");
    }

    private void CloseMini()
    {
        if (_miniWindow is { IsDisposed: false } mini)
        {
            mini.Close(); // unsaved selection text is discarded here
        }
        _miniWindow = null;
    }

    private void Finish()
    {
        if (_finished)
        {
            return;
        }
        _finished = true;
        AppLog.Write("capture-only: finishing");
        _capture.Abort();
        CloseMini();
        _listener.Dispose();
        _capture.Dispose();
        ExitThread();
    }
}
