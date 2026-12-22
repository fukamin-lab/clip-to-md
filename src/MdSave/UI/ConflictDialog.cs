namespace MdSave.UI;

public enum ConflictChoice
{
    Replace,
    Rename,
    KeepBoth,
    Cancel,
}

/// <summary>
/// Compact conflict dialog: 置き換える / 名前を変更 / 両方保持.
/// The title-bar X and Esc are cancellation.
/// </summary>
public sealed class ConflictDialog : Form
{
    internal ConflictDialog(string fileName, bool topMost = false)
    {
        Text = "ClipToMd - 同名ファイル";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        TopMost = topMost;
        Font = UiFonts.Base;
        AutoScaleMode = AutoScaleMode.Dpi;

        var label = new Label
        {
            Text = $"同じ名前のファイルが既に存在します:\n{fileName}\nどうしますか？",
            AutoSize = false,
            Location = new Point(16, 16),
            Size = new Size(340, 72),
        };
        Controls.Add(label);

        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Location = new Point(16, 96),
            Size = new Size(340, 40),
        };

        void Add(string text, ConflictChoice value, bool isDefault)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(88, 30),
                Height = 30,
                Padding = new Padding(8, 0, 8, 0),
            };
            b.Click += (_, _) => Choose(value);
            flow.Controls.Add(b);
            if (isDefault)
            {
                AcceptButton = b;
            }
        }

        Add("置き換える", ConflictChoice.Replace, isDefault: true);
        Add("名前を変更", ConflictChoice.Rename, isDefault: false);
        Add("両方保持", ConflictChoice.KeepBoth, isDefault: false);

        // The title-bar close button and Esc are the cancel affordances.
        // _choice starts as Cancel, so closing the form keeps that result.
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Choose(ConflictChoice.Cancel);
            }
        };

        Controls.Add(flow);

        ClientSize = new Size(372, 150);
        Shown += (_, _) =>
        {
            Activate();
            BringToFront();
        };
    }

    public static ConflictChoice Show(IWin32Window owner, string fileName)
    {
        // MiniWindow is TopMost. An owned modal does not reliably inherit that
        // z-order on every Windows configuration, so mirror it explicitly.
        using var dlg = new ConflictDialog(fileName, owner is Form { TopMost: true });
        dlg.ShowDialog(owner);
        return dlg.Choice;
    }

    private ConflictChoice _choice = ConflictChoice.Cancel;

    internal ConflictChoice Choice => _choice;

    internal void Choose(ConflictChoice choice)
    {
        _choice = choice;
        Close();
    }
}
