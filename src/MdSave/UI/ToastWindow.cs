namespace MdSave.UI;

/// <summary>
/// Unified transient error/notification surface (replaces any tray balloon).
/// Never activated, auto-closes, never contains selected/clipboard content.
/// Success paths show nothing.
/// </summary>
public sealed class ToastWindow : Form
{
    private static readonly int DurationMs = 2600;

    private ToastWindow(string message)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        MinimizeBox = false;
        MaximizeBox = false;
        ControlBox = false;
        BackColor = Color.FromArgb(32, 32, 32);

        var font = UiFonts.Base;
        var textSize = TextRenderer.MeasureText(message, font);
        var padding = new Padding(16, 10, 16, 10);

        var label = new Label
        {
            Text = message,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = font,
            ForeColor = Color.White,
            BackColor = BackColor,
        };
        Controls.Add(label);

        Size = textSize + padding.Size;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x8 /*WS_EX_TOPMOST*/ | 0x8000000 /*WS_EX_NOACTIVATE*/ | 0x80 /*WS_EX_TOOLWINDOW*/;
            return cp;
        }
    }

    /// <summary>Shows a short toast near the anchor point (clamped to the monitor work area).</summary>
    public static void Show(Point anchor, string message)
    {
        var toast = new ToastWindow(message);
        toast.Location = Place(anchor, toast.Size);

        var timer = new System.Windows.Forms.Timer { Interval = DurationMs };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            try { toast.Close(); } catch { }
        };
        timer.Start();
        toast.FormClosed += (_, _) => toast.Dispose();
        toast.Show();
    }

    private static Point Place(Point anchor, Size size)
    {
        try
        {
            var wa = Screen.FromPoint(anchor).WorkingArea;
            int x = anchor.X + 24;
            int y = anchor.Y + 16;
            if (x + size.Width > wa.Right - 8) x = wa.Right - 8 - size.Width;
            if (y + size.Height > wa.Bottom - 8) y = anchor.Y - size.Height - 16;
            x = Math.Max(wa.Left + 8, Math.Min(x, wa.Right - 8 - size.Width));
            y = Math.Max(wa.Top + 8, Math.Min(y, wa.Bottom - 8 - size.Height));
            return new Point(x, y);
        }
        catch
        {
            return anchor;
        }
    }
}
