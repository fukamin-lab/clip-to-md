using System.ComponentModel;
using MdSave.Capture;
using MdSave.Core;

namespace MdSave.UI;

/// <summary>
/// The small popup: filename input (empty), Paste, Save, and a compact
/// Save-folder button at the bottom right. No labels, no preview, no history.
/// </summary>
public sealed class MiniWindow : Form
{
    private readonly TextBox _nameBox;
    private readonly Button _pasteButton;
    private readonly TableLayoutPanel _layout;
    private int _maximumComponentLength = VolumeFileNameLimitProvider.FallbackMaximumComponentLength;

    public CaptureResult Captured { get; }

    /// <summary>Returns the picked folder or null when cancelled.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<string?>? FolderPicker { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Action<string>? SaveRequested { get; set; } // raw input
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<int>? MaximumComponentLengthProvider { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Action<string>? ErrorReporter { get; set; }

    public MiniWindow(CaptureResult captured)
    {
        Captured = captured;

        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        Text = "ClipToMd";
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        MinimizeBox = false;
        MaximizeBox = false;
        ControlBox = true;
        ShowIcon = false;
        SizeGripStyle = SizeGripStyle.Hide;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = UiFonts.Base;
        BackColor = Color.FromArgb(250, 250, 250);
        Padding = new Padding(10);

        _nameBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiFonts.Input,
            Margin = new Padding(0),
        };

        _pasteButton = MakeButton("ペースト", 96);
        _pasteButton.Click += (_, _) => PasteOriginal();

        var saveButton = MakeButton("保存", 88);
        saveButton.Click += (_, _) => SaveRequested?.Invoke(_nameBox.Text);

        var folderButton = new Button
        {
            Text = "保存先…",
            AutoSize = true,
            FlatStyle = FlatStyle.System,
            Font = UiFonts.Small,
        };
        folderButton.Click += (_, _) =>
        {
            // Success is silent; cancelled keeps the previous folder.
            FolderPicker?.Invoke();
            RefreshMaximumComponentLength();
        };

        var bottom = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(0),
            ColumnCount = 5,
            RowCount = 1,
        };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 8));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(_pasteButton, 0, 0);
        bottom.Controls.Add(saveButton, 2, 0);
        bottom.Controls.Add(folderButton, 4, 0);

        _layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(0),
            ColumnCount = 1,
            RowCount = 3,
        };
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 8));
        _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        _layout.Controls.Add(_nameBox, 0, 0);
        _layout.Controls.Add(bottom, 0, 2);
        Controls.Add(_layout);

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
        };

        AcceptButton = saveButton;

        Shown += (_, _) =>
        {
            RefreshMaximumComponentLength();
            Location = WindowPlacement.PlaceNearCursor(Captured.CursorPosition, Size);
            _nameBox.Focus();
        };
    }

    private static Button MakeButton(string text, int width) => new()
    {
        Text = text,
        Width = width,
        Height = 30,
        FlatStyle = FlatStyle.System,
    };

    private void PasteOriginal()
    {
        // Uses the pre-hotkey clipboard text held by CaptureResult,
        // never the current clipboard contents.
        var original = Captured.OriginalClipboardText;
        if (!string.IsNullOrEmpty(original))
        {
            RefreshMaximumComponentLength();
            var lengthError = NameNormalizer.ValidateLength(original, _maximumComponentLength);
            if (lengthError != null)
            {
                ReportError($"ファイル名が長すぎます。最大{_maximumComponentLength}文字です（.mdを含む）。");
                _nameBox.Focus();
                return;
            }
            _nameBox.Text = original.Trim();
            _nameBox.SelectionStart = _nameBox.Text.Length;
        }
        _nameBox.Focus();
    }

    /// <summary>Re-hotkey while open: surface the window instead of recapturing.</summary>
    public void SurfaceAgain()
    {
        if (!Visible)
        {
            return;
        }
        Show();
        Activate();
        _nameBox.Focus();
        _nameBox.SelectAll();
    }

    public void FocusNameInput()
    {
        _nameBox.Focus();
    }

    public void RefreshMaximumComponentLength()
    {
        var value = MaximumComponentLengthProvider?.Invoke()
            ?? VolumeFileNameLimitProvider.FallbackMaximumComponentLength;
        _maximumComponentLength = value > 0 ? value : VolumeFileNameLimitProvider.FallbackMaximumComponentLength;
        _nameBox.MaxLength = _maximumComponentLength;
    }

    private void ReportError(string message)
    {
        if (ErrorReporter != null)
        {
            ErrorReporter(message);
            return;
        }
        ToastWindow.Show(Captured.CursorPosition, message);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80 /*WS_EX_TOOLWINDOW*/;
            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ClientSize = new Size(380, 112);
        RefreshMaximumComponentLength();
    }
}
