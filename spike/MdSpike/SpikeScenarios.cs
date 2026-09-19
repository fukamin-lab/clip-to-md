using MdSave.Capture;
using MdSave.Clipboard;
using MdSave.Hotkey;

namespace MdSpike;

/// <summary>Scenario implementations (condition 4 checklist).</summary>
internal static class SpikeScenarios
{
    private static readonly TimeSpan CopyWait = TimeSpan.FromSeconds(4);

    public static void Run(string name, Action<string, bool, string> report)
    {
        using var host = CreateHost();
        switch (name)
        {
            case "orig_text_selection_same": OrigTextSelectionSame(host, report); break;
            case "orig_image_dib": OrigImageDib(host, report); break;
            case "orig_hdrop_files": OrigHdropFiles(host, report); break;
            case "no_selection_with_text_orig": NoSelectionWithTextOrig(host, report); break;
            case "hotkey_long_press": HotkeyLongPress(host, report); break;
            case "rapid_repress_during_capture": RapidRepressDuringCapture(host, report); break;
            case "repress_while_mini_open": RepressWhileMiniOpen(host, report); break;
            case "ctrl_shift_m_hotkey": CtrlShiftMHotkey(host, report); break;
            default: report(name, false, "unknown scenario"); break;
        }
    }

    private static SpikeHost CreateHost()
    {
        var host = new SpikeHost();
        host.Service = new SelectionCaptureService
        {
            RejectOwnForegroundWindow = false,
            // Tolerate interference from real desktop activity during runs.
            CopyTimeoutOverrideMs = 4000,
        };
        host.Hotkeys = new HotkeyManager(HotkeyCombo.Default);
        host.Service.AttachClipboardListener(host.Hotkeys);
        // Same wiring as the production AppContext.
        host.Hotkeys.HotkeyFired += () => host.Service.HandleHotkey(miniWindowOpen: false, host.Hotkeys.Current.Modifiers, host.Hotkeys.Current.VirtualKey);
        host.Service.Succeeded += r => host.SuccessResult = r;
        host.Service.Failed += m => host.FailureMessage = m;
        host.Service.MiniWindowFocusRequested += () => host.FocusRequested = true;
        return host;
    }

    private static void ShowTarget(SpikeHost host, string text, bool editable)
    {
        host.Target?.Dispose();
        host.Target = new TargetWindow(text, editable);
        host.Target.Show();
        Application.DoEvents();
    }

    private static void RunCapture(SpikeHost host)
    {
        if (host.Target != null)
        {
            // Deterministic preconditions: foreground + focused box + selection.
            EnsureTargetReady(host);

            host.ResetEvents();
            uint seqBefore = NativeMethods.GetClipboardSequenceNumber();
            int selLen = host.Target.Box.SelectionLength;
            bool boxFocused = host.Target.Box.Focused;
            host.Service.HandleHotkey(miniWindowOpen: false, MdSave.Clipboard.NativeMethods.MOD_CONTROL, hotkeyVirtualKey: 0x4D);
            host.PumpUntil(() => host.SuccessResult != null || host.FailureMessage != null, CopyWait);
            Thread.Sleep(100);
            uint seqAfter = NativeMethods.GetClipboardSequenceNumber();

            Console.WriteLine(
                $"  DEBUG seq {seqBefore}->{seqAfter} sel={selLen} boxFocused={boxFocused} " +
                $"polls={host.Service.DebugPolls} sawChange={host.Service.DebugSawChange} " +
                $"timeout={host.Service.DebugTimeoutHit} readAttempts={host.Service.DebugReadAttempts} " +
                $"sent={MdSave.Clipboard.CopySender.LastSent} err={MdSave.Clipboard.CopySender.LastWin32Error} " +
                $"success={host.SuccessResult != null} fail='{host.FailureMessage}' " +
                $"orig='{host.SuccessResult?.OriginalClipboardText}'");
            if (host.Service.DebugSendException != null)
            {
                Console.WriteLine($"  EXC: {host.Service.DebugSendException}");
            }
        }
        else
        {
            host.ResetEvents();
            host.Service.HandleHotkey(miniWindowOpen: false, MdSave.Clipboard.NativeMethods.MOD_CONTROL, hotkeyVirtualKey: 0x4D);
            host.PumpUntil(() => host.SuccessResult != null || host.FailureMessage != null, CopyWait);
        }
    }

    private static void EnsureTargetReady(SpikeHost host)
    {
        var target = host.Target!;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            target.ForceForeground();
            Application.DoEvents();
            if (target.Box.SelectionLength == 0)
            {
                target.Box.SelectAll();
            }
            Application.DoEvents();
            if (target.IsForeground && target.Box.Focused && target.Box.SelectionLength > 0)
            {
                return;
            }
            Thread.Sleep(50);
        }
        throw new InvalidOperationException(
            $"target not ready: fg={target.IsForeground} focused={target.Box.Focused} sel={target.Box.SelectionLength}");
    }

    // --- scenarios ---

    private static void OrigTextSelectionSame(SpikeHost host, Action<string, bool, string> report)
    {
        const string orig = "OX_ALPHA_RESULT";
        ClipboardTestHelper.SetText(orig);
        ShowTarget(host, orig, editable: true);
        host.Target!.SelectAll();
        Application.DoEvents();

        RunCapture(host);

        if (host.SuccessResult == null)
        {
            report("orig_text_selection_same", false, $"no success; failure='{host.FailureMessage}'");
            return;
        }
        var restored = ClipboardTestHelper.GetText();
        var ok = host.SuccessResult.SelectedText == orig
                 && host.SuccessResult.OriginalClipboardText == orig
                 && restored == orig;
        report("orig_text_selection_same", ok,
            $"selected=={host.SuccessResult.SelectedText}, original=={host.SuccessResult.OriginalClipboardText}, restored=={restored}");
    }

    private static void OrigImageDib(SpikeHost host, Action<string, bool, string> report)
    {
        var dib = ClipboardTestHelper.MakeDib(16, 16);
        ClipboardTestHelper.SetRaw(NativeMethods.CF_DIB, dib);
        ShowTarget(host, "selected text over image clipboard", editable: true);
        host.Target!.SelectAll();
        Application.DoEvents();

        RunCapture(host);

        if (host.SuccessResult == null)
        {
            report("orig_image_dib", false, $"no success; failure='{host.FailureMessage}'");
            return;
        }

        var restoredDib = ClipboardTestHelper.ReadFormat(NativeMethods.CF_DIB);
        var dibOk = restoredDib != null && restoredDib.SequenceEqual(dib);
        var textGone = host.SuccessResult.OriginalClipboardText == null;
        report("orig_image_dib", dibOk && textGone,
            $"dibRestored={dibOk} (len={restoredDib?.Length ?? -1}/{dib.Length}), originalTextNull={textGone}");
    }

    private static void OrigHdropFiles(SpikeHost host, Action<string, bool, string> report)
    {
        var dir = Path.Combine(Path.GetTempPath(), "MdSpike-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        try
        {
            var files = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                var f = Path.Combine(dir, $"f{i}.txt");
                File.WriteAllText(f, $"data{i}");
                files.Add(f);
            }
            ClipboardTestHelper.SetHdrop(files);

            ShowTarget(host, "file copy original", editable: true);
            host.Target!.SelectAll();
            Application.DoEvents();

            RunCapture(host);

            if (host.SuccessResult == null)
            {
                report("orig_hdrop_files", false, $"no success; failure='{host.FailureMessage}'");
                return;
            }

            var raw = ClipboardTestHelper.ReadFormat(NativeMethods.CF_HDROP);
            var restoredPaths = raw == null ? Array.Empty<string>() : ClipboardTestHelper.ParseHdrop(raw).ToArray();
            var ok = restoredPaths.Length == files.Count &&
                     files.Zip(restoredPaths, (a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase)).All(x => x);
            report("orig_hdrop_files", ok, $"restored {restoredPaths.Length}/{files.Count} paths");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    private static void NoSelectionWithTextOrig(SpikeHost host, Action<string, bool, string> report)
    {
        const string keep = "KEEP_ME_FILENAME";
        ClipboardTestHelper.SetText(keep);

        // A window whose focused control ignores Ctrl+C (readonly box, no
        // selection): Ctrl+C must be a no-op.
        ShowTarget(host, "", editable: false);
        host.Target!.ForceForeground();
        Application.DoEvents();

        host.ResetEvents();
        var fgBefore = MdSave.Clipboard.NativeMethods.GetForegroundWindow();
        host.Service.HandleHotkey(miniWindowOpen: false, MdSave.Clipboard.NativeMethods.MOD_CONTROL, hotkeyVirtualKey: 0x4D);
        host.PumpUntil(() => host.SuccessResult != null || host.FailureMessage != null, CopyWait + TimeSpan.FromSeconds(3));
        Thread.Sleep(100);

        Console.WriteLine(
            $"  DEBUG noSel fg={fgBefore} state={host.Service.DebugState} snapNull={host.Service.DebugSnapshotNull} " +
            $"polls={host.Service.DebugPolls} timeout={host.Service.DebugTimeoutHit} exc='{host.Service.DebugSendException}'");

        var stillThere = ClipboardTestHelper.GetText() == keep;
        var failed = host.FailureMessage != null && host.SuccessResult == null;
        report("no_selection_with_text_orig", failed && stillThere,
            $"timeout={host.Service.DebugTimeoutHit} failed={failed}, clipboardKept={stillThere}");
    }

    private static void HotkeyLongPress(SpikeHost host, Action<string, bool, string> report)
    {
        const string orig = "LONGPRESS_ORIG";
        ClipboardTestHelper.SetText(orig);
        ShowTarget(host, "long press target text", editable: true);
        host.Target!.SelectAll();
        Application.DoEvents();

        host.ResetEvents();
        int hotkeyCount = 0;
        host.Hotkeys.HotkeyFired += () => hotkeyCount++;

        // Physical Ctrl+M down → hold 400ms → up (MOD_NOREPEAT should deliver one WM_HOTKEY).
        SendComboDown();
        Thread.Sleep(400);
        SendComboUp();

        host.PumpUntil(() => host.SuccessResult != null || host.FailureMessage != null, CopyWait + TimeSpan.FromMilliseconds(500));

        bool textAvail;
        if (!NativeMethods.OpenClipboard(IntPtr.Zero)) { textAvail = false; }
        else { textAvail = NativeMethods.IsClipboardFormatAvailable(NativeMethods.CF_UNICODETEXT); NativeMethods.CloseClipboard(); }

        var ok = hotkeyCount == 1 && host.SuccessResult != null && ClipboardTestHelper.GetText() == orig;
        report("hotkey_long_press", ok,
            $"hotkeys={hotkeyCount}, success={host.SuccessResult != null}, " +
            $"restoreOk={host.Service.LastRestoreOk}, textAvailableAfter={textAvail}, restored=='{ClipboardTestHelper.GetText()}'");
    }

    private static void RapidRepressDuringCapture(SpikeHost host, Action<string, bool, string> report)
    {
        const string orig = "RAPID_ORIG";
        ClipboardTestHelper.SetText(orig);
        ShowTarget(host, "rapid repress target", editable: true);
        host.Target!.SelectAll();
        Application.DoEvents();

        host.ResetEvents();
        int handled = 0;
        host.Service.Succeeded += _ => Interlocked.Increment(ref handled);

        // First press starts Capturing; second press arrives while still Capturing.
        SendComboTap();
        host.PumpUntil(() => false, TimeSpan.FromMilliseconds(80)); // let first start
        SendComboTap();

        host.PumpUntil(() => host.SuccessResult != null || host.FailureMessage != null, CopyWait);
        Thread.Sleep(200); // allow any illegal second completion to surface

        var ok = handled == 1 && host.SuccessResult != null && ClipboardTestHelper.GetText() == orig;
        report("rapid_repress_during_capture", ok,
            $"successCallbacks={handled}, restored=='{ClipboardTestHelper.GetText()}'");
    }

    private static void RepressWhileMiniOpen(SpikeHost host, Action<string, bool, string> report)
    {
        const string orig = "MINI_ORIG";
        ClipboardTestHelper.SetText(orig);
        ShowTarget(host, "mini open target", editable: true);
        host.Target!.SelectAll();
        Application.DoEvents();

        RunCapture(host);
        if (host.SuccessResult == null)
        {
            report("repress_while_mini_open", false, "initial capture failed");
            return;
        }

        host.ResetEvents();
        // Simulate re-hotkey while mini window is open.
        host.Service.HandleHotkey(miniWindowOpen: true, MdSave.Clipboard.NativeMethods.MOD_CONTROL, hotkeyVirtualKey: 0x4D);

        var noRecapture = host.SuccessResult == null && host.FailureMessage == null;
        var focusReq = host.FocusRequested;
        report("repress_while_mini_open", noRecapture && focusReq,
            $"recaptured={!noRecapture}, focusRequested={focusReq}");
    }

    // --- input synthesis ---

    private static void SendInputs(NativeMethods.INPUT[] inputs)
    {
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs,
            System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>());
        if (sent != inputs.Length)
        {
            throw new InvalidOperationException("SendInput failed in spike");
        }
    }

    private static void SendComboDown() => SendInputs(new[]
    {
        Key(0x11, down: true), // Ctrl
        Key(0x4D, down: true), // M
    });

    private static void SendComboUp() => SendInputs(new[]
    {
        Key(0x4D, down: false),
        Key(0x11, down: false),
    });

    private static void SendComboTap()
    {
        SendComboDown();
        SendComboUp();
    }

    /// <summary>Ctrl+Shift+M hotkey tap for the shift-release regression test.</summary>
    private static void SendCtrlShiftMTap()
    {
        SendInputs(new[]
        {
            Key(0x11, down: true), // Ctrl
            Key(0x10, down: true), // Shift
            Key(0x4D, down: true), // M
        });
        SendInputs(new[]
        {
            Key(0x4D, down: false),
            Key(0x10, down: false),
            Key(0x11, down: false),
        });
    }

    /// <summary>
    /// Ctrl+Shift+M で登録し直したホットキーの取得が成功すること。
    /// 解放待ちキーに VK_SHIFT / VK_CONTROL / 主キーが含まれることを確認
    /// （Shift押下中の送信が Ctrl+Shift+C 化する回帰の防止）。
    /// </summary>
    private static void CtrlShiftMHotkey(SpikeHost host, Action<string, bool, string> report)
    {
        const string orig = "SHIFT_COMBO_ORIG";
        if (!host.Hotkeys.TryChange(new HotkeyCombo(
                MdSave.Clipboard.NativeMethods.MOD_CONTROL | MdSave.Clipboard.NativeMethods.MOD_SHIFT, 0x4D)))
        {
            report("ctrl_shift_m_hotkey", false, "TryChange to Ctrl+Shift+M failed");
            return;
        }

        try
        {
            ClipboardTestHelper.SetText(orig);
            ShowTarget(host, "ctrl shift m target", editable: true);
            host.Target!.SelectAll();
            Application.DoEvents();

            host.ResetEvents();
            EnsureTargetReady(host);
            SendCtrlShiftMTap();

            host.PumpUntil(() => host.SuccessResult != null || host.FailureMessage != null, CopyWait);
            Thread.Sleep(150);

            var waitKeys = host.Service.DebugLastWaitKeys ?? Array.Empty<ushort>();
            var waitsShift = waitKeys.Contains((ushort)0x10);
            var waitsCtrl = waitKeys.Contains((ushort)0x11);
            var waitsMain = waitKeys.Contains((ushort)0x4D);

            var ok = host.SuccessResult != null
                     && host.SuccessResult.SelectedText == "ctrl shift m target"
                     && ClipboardTestHelper.GetText() == orig
                     && waitsShift && waitsCtrl && waitsMain;

            report("ctrl_shift_m_hotkey", ok,
                $"success={host.SuccessResult != null}, restored=='{ClipboardTestHelper.GetText()}', " +
                $"waitKeys=[{string.Join(",", waitKeys)}] shift={waitsShift} ctrl={waitsCtrl} main={waitsMain}");
        }
        finally
        {
            // Restore the default combo so other scenarios stay unaffected.
            host.Hotkeys.TryChange(HotkeyCombo.Default);
        }
    }

    private static NativeMethods.INPUT Key(ushort vk, bool down) => new()
    {
        type = NativeMethods.INPUT_KEYBOARD,
        u = new NativeMethods.INPUTUNION
        {
            ki = new NativeMethods.KEYBDINPUT
            {
                wVk = vk,
                dwFlags = down ? 0u : NativeMethods.KEYEVENTF_KEYUP,
            },
        },
    };
}
