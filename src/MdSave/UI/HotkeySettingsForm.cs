using System.ComponentModel;
using MdSave.Clipboard;
using MdSave.Hotkey;

namespace MdSave.UI;

/// <summary>
/// Small dialog that captures the actually pressed key combination
/// (no text entry of key names).
/// </summary>
public sealed class HotkeySettingsForm : Form
{
    private readonly Label _currentLabel;
    private readonly TextBox _captureBox;
    private readonly Label _hintLabel;
    private readonly Button _okButton;
    private HotkeyCombo? _candidate;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<HotkeyCombo, bool>? TryApply { get; set; }

    public HotkeySettingsForm(HotkeyCombo current)
    {
        Text = "ショートカット設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = UiFonts.Base;
        AutoScaleMode = AutoScaleMode.Dpi;

        _currentLabel = new Label
        {
            Text = $"現在のショートカット: {current.Display}",
            Location = new Point(16, 14),
            Size = new Size(360, 24),
            AutoSize = false,
        };

        _captureBox = new TextBox
        {
            ReadOnly = true,
            BackColor = Color.White,
            Location = new Point(16, 44),
            Size = new Size(360, 30),
            TextAlign = HorizontalAlignment.Center,
            TabStop = true,
        };
        _captureBox.KeyDown += CaptureKeyDown;
        _captureBox.KeyPress += (_, e) => e.Handled = true;

        _hintLabel = new Label
        {
            Text = "新しいキーの組み合わせを押してください（Ctrl/Alt/Win を含む）",
            ForeColor = Color.DimGray,
            Location = new Point(16, 82),
            Size = new Size(360, 22),
            AutoSize = false,
        };

        var ok = new Button { Text = "OK", DialogResult = DialogResult.None, Location = new Point(196, 116), Size = new Size(84, 32), Enabled = false };
        ok.Click += OkClicked;
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Location = new Point(292, 116), Size = new Size(84, 32) };
        CancelButton = cancel;

        Controls.AddRange(new Control[] { _currentLabel, _captureBox, _hintLabel, ok, cancel });
        _okButton = ok;

        ClientSize = new Size(392, 164);
        Shown += (_, _) => _captureBox.Focus();
    }

    private void CaptureKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        bool winKeyDown =
            (NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) != 0 ||
            (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0;

        if (IsBareModifier(e.KeyCode))
        {
            // Show modifiers in progress without committing.
            var modsInProgress = BuildCombo(e.Modifiers, winKeyDown, null);
            if (modsInProgress == null && winKeyDown || e.KeyCode is Keys.LWin or Keys.RWin)
            {
                _hintLabel.Text = "修飾キーのみです。主キーも押してください";
                _hintLabel.ForeColor = Color.DimGray;
            }
            return;
        }

        var combo = BuildCombo(e.Modifiers, winKeyDown, e.KeyCode);
        if (combo == null)
        {
            _hintLabel.Text = "Ctrl / Alt / Win のいずれかを含めてください";
            _hintLabel.ForeColor = Color.Firebrick;
            _candidate = null;
            _okButton.Enabled = false;
            _captureBox.Text = string.Empty;
            return;
        }

        _candidate = combo;
        _captureBox.Text = combo.Value.Display;
        _hintLabel.Text = "OK を押すと適用されます";
        _hintLabel.ForeColor = Color.DimGray;
        _okButton.Enabled = true;
    }

    private static bool IsBareModifier(Keys key) => key is
        Keys.ControlKey or Keys.Control or Keys.ShiftKey or Keys.Shift or
        Keys.Menu or Keys.Alt or Keys.LWin or Keys.RWin or
        Keys.LControlKey or Keys.RControlKey or Keys.LShiftKey or Keys.RShiftKey or
        Keys.LMenu or Keys.RMenu;

    private static HotkeyCombo? BuildCombo(Keys eModifiers, bool winKeyDown, Keys? keyCode)
    {
        uint mods = 0;
        if (eModifiers.HasFlag(Keys.Control)) mods |= NativeMethods.MOD_CONTROL;
        if (eModifiers.HasFlag(Keys.Alt)) mods |= NativeMethods.MOD_ALT;
        if (eModifiers.HasFlag(Keys.Shift)) mods |= NativeMethods.MOD_SHIFT;
        // KeyEventArgs.Modifiers does not report the Win key reliably.
        if (winKeyDown) mods |= NativeMethods.MOD_WIN;

        if ((mods & (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_WIN)) == 0)
        {
            return null; // Ctrl/Alt/Win required.
        }
        if (keyCode == null || IsBareModifier(keyCode.Value))
        {
            return null;
        }
        uint vk = (uint)keyCode.Value & 0xFF;
        return new HotkeyCombo(mods, vk);
    }

    private void OkClicked(object? sender, EventArgs e)
    {
        if (_candidate == null)
        {
            return;
        }
        if (TryApply?.Invoke(_candidate.Value) == true)
        {
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            MessageBox.Show(this, "このショートカットは登録できませんでした", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
