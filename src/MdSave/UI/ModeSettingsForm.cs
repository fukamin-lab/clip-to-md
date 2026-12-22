using MdSave.Core;
using MdSave.Hotkey;

namespace MdSave.UI;

/// <summary>
/// Settings form shown when the executable is launched without arguments
/// in on-demand mode (and the entry point for switching modes). Mode,
/// save folder and shortcut key are edited here; applying the form also
/// performs the mode bookkeeping (shortcut key vs. autostart entry).
/// </summary>
public sealed class ModeSettingsForm : Form
{
    private readonly AppSettings _settings;
    private HotkeyCombo _combo;

    private readonly RadioButton _onDemandRadio;
    private readonly RadioButton _residentRadio;
    private readonly Label _modeNote;
    private readonly Label _folderLabel;
    private readonly Label _hotkeyLabel;

    public ModeSettingsForm(AppSettings settings)
    {
        _settings = settings;
        _combo = settings.Hotkey.HasRequiredModifier ? settings.Hotkey : HotkeyCombo.Default;

        Text = "ClipToMd の設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = true;
        Font = UiFonts.Base;
        ClientSize = new Size(480, 330);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 5,
            Padding = new Padding(14),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Controls.Add(layout);

        _onDemandRadio = new RadioButton
        {
            Text = "都度起動（ショートカットキーで起動）",
            AutoSize = true,
            Checked = !settings.ResidentMode,
        };
        _residentRadio = new RadioButton
        {
            Text = "常駐する（ログイン時に自動起動）",
            AutoSize = true,
            Checked = settings.ResidentMode,
        };
        _onDemandRadio.CheckedChanged += (_, _) => UpdateModeNote();
        _residentRadio.CheckedChanged += (_, _) => UpdateModeNote();

        var modePanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
        };
        modePanel.Controls.Add(_onDemandRadio);
        modePanel.Controls.Add(_residentRadio);
        layout.Controls.Add(new Label { Text = "モード", AutoSize = true, Margin = new Padding(0, 6, 10, 0) }, 0, 0);
        layout.SetColumnSpan(modePanel, 2);
        layout.Controls.Add(modePanel, 1, 0);

        _modeNote = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(90, 90, 90),
        };
        layout.Controls.Add(new Label { Text = "", AutoSize = true }, 0, 1);
        layout.SetColumnSpan(_modeNote, 2);
        layout.Controls.Add(_modeNote, 1, 1);

        layout.Controls.Add(new Label { Text = "保存先", AutoSize = true, Margin = new Padding(0, 6, 10, 0) }, 0, 2);
        _folderLabel = new Label
        {
            Text = settings.SaveFolder ?? "（未設定）",
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        layout.Controls.Add(_folderLabel, 1, 2);
        var folderButton = new Button { Text = "変更…", AutoSize = true };
        folderButton.Click += (_, _) => PickFolder();
        layout.Controls.Add(folderButton, 2, 2);

        layout.Controls.Add(new Label { Text = "ショートカットキー", AutoSize = true, Margin = new Padding(0, 6, 10, 0) }, 0, 3);
        _hotkeyLabel = new Label
        {
            Text = _combo.Display,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        layout.Controls.Add(_hotkeyLabel, 1, 3);
        var hotkeyButton = new Button { Text = "変更…", AutoSize = true };
        hotkeyButton.Click += (_, _) => PickHotkey();
        layout.Controls.Add(hotkeyButton, 2, 3);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            WrapContents = false,
        };
        var saveButton = new Button { Text = "保存して閉じる", AutoSize = true };
        saveButton.Click += (_, _) => SaveAndClose();
        var cancelButton = new Button { Text = "キャンセル", AutoSize = true };
        cancelButton.Click += (_, _) => Close();
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(new Label { Text = "", AutoSize = true }, 0, 4);
        layout.SetColumnSpan(buttons, 2);
        layout.Controls.Add(buttons, 1, 4);

        UpdateModeNote();
    }

    private void UpdateModeNote()
    {
        _modeNote.Text = _residentRadio.Checked
            ? "ログイン時に自動で起動し、トレイに常駐します。キーへの反応は速い代わりに、常時メモリを使います。"
            : "キーを押したときだけ起動して取り込み、終わると終了します。通常はメモリを使いません。Win キーを含む組み合わせは使えません。";
    }

    private void PickFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Markdownの保存先フォルダを選択してください",
            ShowNewFolderButton = true,
            UseDescriptionForTitle = true,
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _settings.SaveFolder = dlg.SelectedPath;
            _folderLabel.Text = dlg.SelectedPath;
        }
    }

    private void PickHotkey()
    {
        using var form = new HotkeySettingsForm(_combo);
        form.TryApply = combo =>
        {
            _combo = combo;
            _hotkeyLabel.Text = combo.Display;
            return true;
        };
        form.ShowDialog(this);
    }

    private void SaveAndClose()
    {
        _settings.HotkeyModifiers = _combo.Modifiers;
        _settings.HotkeyKey = _combo.VirtualKey;
        _settings.ResidentMode = _residentRadio.Checked;
        _settings.FirstRunPrompted = true;

        if (_settings.ResidentMode)
        {
            SettingsStore.Save(_settings);
            ShortcutHelper.ClearHotkey();
            ShortcutHelper.EnsureSettingsShortcut();
            AutoStartManager.EnsureRegistered();
            Close();
            return;
        }

        if (!ShortcutHelper.ApplyHotkey(_combo))
        {
            MessageBox.Show(this,
                "この組み合わせはショートカットキーに使えません（Win キーは不可）。Ctrl / Alt を含む組み合わせに変更してください。",
                "ClipToMd", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SettingsStore.Save(_settings);
        ShortcutHelper.EnsureSettingsShortcut();
        AutoStartManager.Remove();
        Close();
    }
}
