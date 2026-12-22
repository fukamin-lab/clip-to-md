using MdSave.Clipboard;

namespace MdSave.Hotkey;

/// <summary>
/// Owns the hidden message window used for WM_HOTKEY and WM_CLIPBOARDUPDATE.
/// Must be created and used on the STA UI thread only.
/// </summary>
public sealed class HotkeyManager : IDisposable
{
    private const int HotkeyId = 1;
    private const int ProbeId = 2; // short-lived registration used by TryChange

    private readonly MessageWindow _window;
    private HotkeyCombo _current;
    private bool _registered;

    public event Action? HotkeyFired;
    public event Action? ClipboardUpdated;

    public HotkeyManager(HotkeyCombo initial) : this(initial, registerHotkey: true)
    {
    }

    /// <summary>With registerHotkey: false only the clipboard listener is
    /// set up (on-demand capture mode); no global hotkey is held.</summary>
    public HotkeyManager(HotkeyCombo initial, bool registerHotkey)
    {
        _window = new MessageWindow();
        try
        {
            _window.HotkeyReceived += id => { if (id == HotkeyId) HotkeyFired?.Invoke(); };
            _window.ClipboardUpdated += () => ClipboardUpdated?.Invoke();

            if (!NativeMethods.AddClipboardFormatListener(_window.Handle))
            {
                throw new InvalidOperationException("AddClipboardFormatListener failed");
            }

            if (registerHotkey)
            {
                if (!Register(initial))
                {
                    throw new InvalidOperationException("Initial hotkey registration failed");
                }
                _registered = true;
            }
            _current = initial;
        }
        catch
        {
            // Avoid leaking a created handle when construction fails.
            TryCleanupListener();
            TryReleaseHandle();
            throw;
        }
    }

    public HotkeyCombo Current => _current;

    /// <summary>False when registration failed and could not be rolled back.</summary>
    public bool IsRegistered => _registered;

    /// <summary>
    /// Tries to switch to a new combination. The new combination is probe-
    /// registered under a second id while the old one stays active; only after
    /// the probe succeeds is the switch performed. On failure the previously
    /// registered combination is restored and false is returned.
    /// </summary>
    public bool TryChange(HotkeyCombo combo)
    {
        if (!_registered || combo.Equals(_current))
        {
            return combo.Equals(_current) && _registered;
        }

        // Probe: hold the new combination briefly without touching the old one.
        if (!NativeMethods.RegisterHotKey(_window.Handle, ProbeId, combo.RegistrationModifiers, combo.VirtualKey))
        {
            return false;
        }
        NativeMethods.UnregisterHotKey(_window.Handle, ProbeId);

        // Switch. The window between these two calls is minimal.
        NativeMethods.UnregisterHotKey(_window.Handle, HotkeyId);
        if (Register(combo))
        {
            _current = combo;
            return true;
        }

        // Re-bind lost a race: restore the old combination.
        if (!Register(_current))
        {
            _registered = false;
        }
        return false;
    }

    public void Unregister()
    {
        NativeMethods.UnregisterHotKey(_window.Handle, HotkeyId);
        NativeMethods.UnregisterHotKey(_window.Handle, ProbeId);
        _registered = false;
    }

    private bool Register(HotkeyCombo combo)
        => NativeMethods.RegisterHotKey(_window.Handle, HotkeyId, combo.RegistrationModifiers, combo.VirtualKey);

    private void TryCleanupListener()
    {
        try { NativeMethods.RemoveClipboardFormatListener(_window.Handle); } catch { }
    }

    private void TryReleaseHandle()
    {
        try { if (_window.Handle != IntPtr.Zero) _window.ReleaseHandle(); } catch { }
    }

    public void Dispose()
    {
        Unregister();
        TryCleanupListener();
        TryReleaseHandle();
    }

    private sealed class MessageWindow : NativeWindow
    {
        public event Action<int>? HotkeyReceived;
        public event Action? ClipboardUpdated;

        public MessageWindow()
        {
            var cp = new CreateParams
            {
                Caption = "ClipToMd message window",
                Style = 0,
                ExStyle = 0,
                Parent = IntPtr.Zero,
            };
            CreateHandle(cp);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case NativeMethods.WM_HOTKEY:
                    HotkeyReceived?.Invoke(m.WParam.ToInt32());
                    break;
                case NativeMethods.WM_CLIPBOARDUPDATE:
                    ClipboardUpdated?.Invoke();
                    break;
            }
            base.WndProc(ref m);
        }
    }
}
