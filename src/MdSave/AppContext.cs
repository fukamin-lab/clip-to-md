using MdSave.Capture;
using MdSave.Clipboard;
using MdSave.Core;
using MdSave.Hotkey;
using MdSave.UI;

namespace MdSave;

/// <summary>
/// Application root. Wires tray, hotkey, capture service, mini window and
/// save flow together on the single STA UI thread.
/// </summary>
public sealed class AppContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly HotkeyManager _hotkeyManager;
    private readonly SelectionCaptureService _capture;
    private readonly TrayController _tray;
    private readonly IFileNameLimitProvider _fileNameLimitProvider = new VolumeFileNameLimitProvider();

    private MiniWindow? _miniWindow;

    public AppContext()
    {
        _settings = SettingsStore.Load();

        var combo = _settings.Hotkey.HasRequiredModifier ? _settings.Hotkey : HotkeyCombo.Default;
        bool usedFallback = false;
        HotkeyManager manager;
        try
        {
            manager = new HotkeyManager(combo);
        }
        catch
        {
            // Registration failed → use Ctrl+Alt+M for this session.
            manager = new HotkeyManager(HotkeyCombo.Fallback);
            usedFallback = true;
            if (combo == HotkeyCombo.Default)
            {
                // README-documented auto-switch covers the default combo only;
                // a saved custom shortcut is never overwritten by a transient failure.
                _settings.HotkeyModifiers = HotkeyCombo.Fallback.Modifiers;
                _settings.HotkeyKey = HotkeyCombo.Fallback.VirtualKey;
                SettingsStore.Save(_settings);
            }
        }

        if (usedFallback)
        {
            ToastWindow.Show(Cursor.Position,
                $"{combo.Display} は使用できなかったため {HotkeyCombo.Fallback.Display} を登録しました");
        }

        _hotkeyManager = manager;
        _capture = new SelectionCaptureService();
        _capture.AttachClipboardListener(manager);
        _capture.Succeeded += OnCaptureSucceeded;
        _capture.Failed += OnCaptureFailed;
        _capture.MiniWindowFocusRequested += () => _miniWindow?.SurfaceAgain();

        manager.HotkeyFired += () => _capture.HandleHotkey(IsMiniOpen(), manager.Current.Modifiers, manager.Current.VirtualKey);

        _tray = new TrayController();
        _tray.UpdateTooltip($"ClipToMd（{_hotkeyManager.Current.Display}）");
        _tray.SaveFolderRequested += PromptFolderFromTray;
        _tray.HotkeySettingsRequested += PromptHotkeySettings;
        _tray.ExitRequested += ExitApplication;

        PrewarmMiniWindow();

        AutoStartManager.EnsureRegistered();

        if (!_settings.FirstRunPrompted)
        {
            PromptInitialFolder();
        }
    }

    /// <summary>
    /// Pays the one-time UI costs (JIT, font creation, GDI/IME setup for the
    /// name box) at startup instead of on the first capture, so the first
    /// mini window appears without a multi-second stall. The throwaway
    /// window is never shown; forcing its handle creates the child controls.
    /// </summary>
    private static void PrewarmMiniWindow()
    {
        try
        {
            AppLog.Write("mini: prewarm start");
            using var warm = new MiniWindow(new CaptureResult("", null, Cursor.Position));
            _ = warm.Handle;
            warm.PerformLayout();
            AppLog.Write("mini: prewarm done");
        }
        catch (Exception ex)
        {
            AppLog.Write($"mini: prewarm failed: {ex.GetType().Name}");
        }
    }

    // --- First run / folder selection ---

    /// <summary>
    /// 初回起動時だけフォルダ選択を出す。キャンセルしても「案内表示済み」を記録するため、
    /// 以後の起動・再ログインで再表示しない。保存先は未設定のまま常駐し、
    /// 実際に保存しようとした時点、またはトレイ／小窓の「保存先…」で改めて選べる。
    /// </summary>
    private void PromptInitialFolder()
    {
        var picked = PickFolderDialog();

        // キャンセルの場合も案内表示済みとして記録（再起動で再表示しない）。
        _settings.FirstRunPrompted = true;
        if (picked != null)
        {
            _settings.SaveFolder = picked;
            _settings.SetupCompleted = true;
        }
        SettingsStore.Save(_settings);
    }

    private void PromptFolderFromTray()
    {
        var picked = PickFolderDialog();
        if (picked != null)
        {
            _settings.SaveFolder = picked;
            SettingsStore.Save(_settings);
        }
        // Cancelled: keep previous folder.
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

    // --- Capture flow ---

    private bool IsMiniOpen() => _miniWindow is { IsDisposed: false } && _miniWindow.Visible;

    private void OnCaptureFailed(string message)
    {
        ToastWindow.Show(Cursor.Position, message);
    }

    private void OnCaptureSucceeded(CaptureResult result)
    {
        AppLog.Write("mini: success handler entry");
        CloseMini();

        if (!_capture.LastRestoreOk)
        {
            // Mandatory guarantee could not be honored; tell the user briefly.
            ToastWindow.Show(result.CursorPosition, "クリップボードの復元に失敗しました");
        }

        AppLog.Write("mini: constructing");
        var mini = new MiniWindow(result);
        AppLog.Write("mini: constructed");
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
        };
        _miniWindow = mini;
        mini.Shown += (_, _) => AppLog.Write("mini: shown");
        mini.Show();
        AppLog.Write("mini: show returned");
    }

    // --- Save flow ---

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
                // Raced between the existence check and exclusive create.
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
                // Back to the mini window; name and captured text are kept.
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
            // Silent success: just close.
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

    // --- Hotkey settings ---

    private void PromptHotkeySettings()
    {
        using var form = new HotkeySettingsForm(_hotkeyManager.Current);
        form.TryApply = combo =>
        {
            if (!_hotkeyManager.TryChange(combo))
            {
                // Old shortcut kept where possible; surface reality either way.
                ToastWindow.Show(Cursor.Position,
                    _hotkeyManager.IsRegistered
                        ? "このショートカットは登録できませんでした"
                        : "ショートカットの登録に失敗しました。再度設定してください");
                _tray.UpdateTooltip(_hotkeyManager.IsRegistered
                    ? $"ClipToMd（{_hotkeyManager.Current.Display}）"
                    : "ClipToMd（ホットキー未登録）");
                return false;
            }
            _settings.HotkeyModifiers = combo.Modifiers;
            _settings.HotkeyKey = combo.VirtualKey;
            SettingsStore.Save(_settings);
            _tray.UpdateTooltip($"ClipToMd（{combo.Display}）");
            return true;
        };
        form.ShowDialog();
    }

    // --- Exit ---

    private void ExitApplication()
    {
        // Restore any in-flight capture before tearing down (protects the
        // original clipboard when quitting mid-capture).
        _capture.Abort();
        CloseMini(); // discard any unsaved selection text
        _hotkeyManager.Dispose();
        _capture.Dispose();
        _tray.Dispose();
        Application.Exit();
    }
}
