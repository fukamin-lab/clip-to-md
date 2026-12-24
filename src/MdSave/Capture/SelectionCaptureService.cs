using System.Diagnostics;
using System.Text;
using MdSave.Clipboard;
using MdSave.Core;

namespace MdSave.Capture;

public enum CaptureState
{
    Idle,
    Capturing,
    Restoring,
}

/// <summary>Result handed to the UI after a successful selection capture.</summary>
public sealed record CaptureResult(
    string SelectedText,
    string? OriginalClipboardText,
    Point CursorPosition);

/// <summary>
/// Orchestrates: snapshot clipboard → Ctrl+C to foreground app → wait for
/// completion (sequence number polling on the message loop, no fixed sleeps)
/// → read text → restore original clipboard → notify UI.
/// Single-flight; runs entirely on the STA UI thread. WM_CLIPBOARDUPDATE is
/// deliberately not used for completion detection (reentrancy hazard found by
/// the spike); the state machine gates all transitions:
/// Idle → Capturing → (Restoring →) Idle.
/// </summary>
public sealed class SelectionCaptureService : IDisposable
{
    private static readonly TimeSpan CopyTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReadGrace = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan KeyReleaseWait = TimeSpan.FromMilliseconds(600);
    private static readonly int PollIntervalMs = 40;

    private CaptureState _state = CaptureState.Idle;
    private ClipboardSnapshot? _pendingSnapshot;
    private uint _baselineSequence;
    private long _deadlineTicks;
    private long _readDeadlineTicks;
    private Point _cursorAtHotkey;
    private bool _restoreOk;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private readonly System.Windows.Forms.Timer _pollTimer;

    public event Action<CaptureResult>? Succeeded;
    public event Action<string>? Failed;
    public event Action? MiniWindowFocusRequested;

    public SelectionCaptureService()
    {
        _pollTimer = new System.Windows.Forms.Timer { Interval = PollIntervalMs };
        _pollTimer.Tick += (_, _) => PollCopyCompletion();
    }

    public void AttachClipboardListener(Hotkey.HotkeyManager manager)
    {
        manager.ClipboardUpdated += OnClipboardUpdate;
    }

    /// <summary>Test hook (spike): overrides the copy-completion timeout.</summary>
    public int CopyTimeoutOverrideMs { get; set; }

    private TimeSpan EffectiveCopyTimeout => CopyTimeoutOverrideMs > 0
        ? TimeSpan.FromMilliseconds(CopyTimeoutOverrideMs)
        : CopyTimeout;

    /// <summary>Entry point for WM_HOTKEY. Always called on the UI thread.</summary>
    public void HandleHotkey(bool miniWindowOpen, uint hotkeyModifiers, uint hotkeyVirtualKey)
    {
        if (_state != CaptureState.Idle)
        {
            // Re-press during capture/restore: ignore (single-flight).
            return;
        }

        if (miniWindowOpen)
        {
            // Do not recapture while the mini window is up.
            MiniWindowFocusRequested?.Invoke();
            return;
        }

        IntPtr fg = NativeMethods.GetForegroundWindow();
        AppLog.Write($"capture: hotkey, fg={DescribeWindow(fg)}");
        if (fg == IntPtr.Zero || (RejectOwnForegroundWindow && IsOwnWindow(fg)))
        {
            AppLog.Write("capture: fail reason=foreground-unavailable-or-own");
            Fail("選択したテキストを取得できませんでした");
            return;
        }
        ForegroundWindow = fg;

        // Cursor position is captured at hotkey time (spec: popup near the
        // pointer as it was when the hotkey was pressed).
        _cursorAtHotkey = Cursor.Position;

        _pendingSnapshot = ClipboardGuard.TryCapture();
        if (_pendingSnapshot == null)
        {
            // Clipboard locked by another process; nothing was modified.
            DebugSnapshotNull = true;
            AppLog.Write("capture: fail reason=clipboard-snapshot-unavailable");
            Fail("選択したテキストを取得できませんでした");
            return;
        }

        // Baseline AFTER preservation completes, immediately before SendInput:
        // reading delay-rendered formats during capture may bump the sequence.
        _baselineSequence = NativeMethods.GetClipboardSequenceNumber();
        _readDeadlineTicks = 0;

        _state = CaptureState.Capturing;
        try
        {
            var keys = CopySender.BuildReleaseWaitKeys(hotkeyModifiers, (ushort)hotkeyVirtualKey);
            DebugLastWaitKeys = keys;
            CopySender.WaitForPhysicalRelease(keys, KeyReleaseWait);
            var stillDown = keys.Where(k => CopySender.AnyKeyDown(k)).ToList();
            AppLog.Write($"capture: release-wait done, stillDown=[{string.Join(",", stillDown.Select(k => "0x" + k.ToString("X2")))}]");
            CopySender.SendCtrlC();
            AppLog.Write($"capture: sendInput sent={CopySender.LastSent} err={CopySender.LastWin32Error} baseline={_baselineSequence}");
        }
        catch (Exception ex)
        {
            DebugSendException = ex.ToString();
            AppLog.Write($"capture: fail reason=send-exception {ex.GetType().Name}: {ex.Message}");
            FailAndRestore();
            return;
        }

        _deadlineTicks = _clock.ElapsedMilliseconds + (long)EffectiveCopyTimeout.TotalMilliseconds;
        _pollTimer.Start();
    }

    /// <summary>
    /// Cancels any in-flight operation and restores the original clipboard.
    /// Called from the exit path so a mid-capture quit cannot leave the user's
    /// clipboard replaced by the copied selection text.
    /// </summary>
    public void Abort()
    {
        _pollTimer.Stop();
        if (_state != CaptureState.Idle)
        {
            RestorePending();
        }
    }

    /// <summary>Foreground window recorded at hotkey time (the copy target).</summary>
    public IntPtr ForegroundWindow { get; private set; }

    /// <summary>Result of the last restore performed (false = original clipboard may be lost).</summary>
    public bool LastRestoreOk => _restoreOk;

    /// <summary>
    /// Production rejects copying from our own process windows.
    /// Test hooks (spike) disable this to drive the pipeline deterministically.
    /// </summary>
    public bool RejectOwnForegroundWindow { get; set; } = true;

    private void OnClipboardUpdate()
    {
        // Intentionally no immediate action. WM_CLIPBOARDUPDATE can arrive
        // synchronously nested inside the copying control's message chain while
        // that window still holds the clipboard open; reacting here reads too
        // early (found by the spike). The poll timer checks the sequence number
        // from a clean message-loop position instead. Restoring-state updates
        // are ignored by construction because this handler does nothing.
    }

    private void PollCopyCompletion()
    {
        if (_state != CaptureState.Capturing)
        {
            return;
        }

        DebugPolls++;
        uint seq = NativeMethods.GetClipboardSequenceNumber();

        if (seq == _baselineSequence && _readDeadlineTicks == 0)
        {
            // No copy observed yet.
            if (_clock.ElapsedMilliseconds >= _deadlineTicks)
            {
                DebugTimeoutHit = true;
                AppLog.Write($"capture: fail reason=copy-timeout polls={DebugPolls} baseline={_baselineSequence}");
                _pollTimer.Stop();
                FailAndRestore();
            }
            return;
        }

        if (_readDeadlineTicks == 0)
        {
            DebugSawChange = true;
            DebugObservedSeq = seq;
            _readDeadlineTicks = _clock.ElapsedMilliseconds + (long)ReadGrace.TotalMilliseconds;
        }

        // Copy observed; give the source app a few more ticks to release the
        // clipboard, attempting one non-blocking read per tick.
        var selected = TryReadOnce();

        if (!string.IsNullOrEmpty(selected))
        {
            _pollTimer.Stop();
            FinishCapture(selected!);
            return;
        }

        if (_clock.ElapsedMilliseconds >= _readDeadlineTicks)
        {
            AppLog.Write($"capture: fail reason=changed-but-unreadable polls={DebugPolls} readAttempts={DebugReadAttempts} observedSeq={DebugObservedSeq}");
            _pollTimer.Stop();
            FailAndRestore();
        }
    }

    private string? TryReadOnce()
    {
        DebugReadAttempts++;
        try
        {
            return ClipboardGuard.ReadText();
        }
        catch
        {
            return null;
        }
    }

    private void FinishCapture(string selected)
    {
        var originalText = _pendingSnapshot?.OriginalText;
        RestorePending();
        AppLog.Write($"capture: succeeded polls={DebugPolls} readAttempts={DebugReadAttempts} textLen={selected.Length}");
        Succeeded?.Invoke(new CaptureResult(selected, originalText, _cursorAtHotkey));
    }

    private void FailAndRestore()
    {
        RestorePending();
        Fail("選択したテキストを取得できませんでした");
    }

    private void Fail(string message)
    {
        Failed?.Invoke(message);
    }

    private void RestorePending()
    {
        var snap = _pendingSnapshot;
        _pendingSnapshot = null;
        _state = CaptureState.Restoring;
        try
        {
            _restoreOk = snap == null || ClipboardGuard.Restore(snap);
        }
        finally
        {
            _state = CaptureState.Idle;
        }
    }

    private static string DescribeWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return "none";
        }
        var className = new StringBuilder(256);
        NativeMethods.GetClassName(hwnd, className, className.Capacity);
        var titleBuilder = new StringBuilder(512);
        NativeMethods.GetWindowText(hwnd, titleBuilder, titleBuilder.Capacity);
        string title = titleBuilder.ToString();
        if (title.Length > 80)
        {
            title = title[..80];
        }
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        string proc = "?";
        try
        {
            proc = Process.GetProcessById((int)pid).ProcessName;
        }
        catch
        {
            // Process may have exited; pid alone is still useful.
        }
        return $"hwnd=0x{hwnd.ToInt64():X} class={className} title=\"{title}\" pid={pid} proc={proc}";
    }

    private static bool IsOwnWindow(IntPtr hwnd)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == (uint)Environment.ProcessId;
    }

    // --- diagnostics (used by the spike harness; harmless in production) ---
    public int DebugPolls { get; private set; }
    public bool DebugSawChange { get; private set; }
    public bool DebugTimeoutHit { get; private set; }
    public int DebugReadAttempts { get; private set; }
    public string? DebugSendException { get; private set; }
    public uint DebugBaseline => _baselineSequence;
    public uint DebugObservedSeq { get; private set; }
    public CaptureState DebugState => _state;
    public bool DebugSnapshotNull { get; private set; }
    public IReadOnlyList<ushort>? DebugLastWaitKeys { get; private set; }

    public void Dispose()
    {
        _pollTimer.Stop();
        _pollTimer.Dispose();
    }
}
