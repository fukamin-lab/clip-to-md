namespace MdSave.UI;

/// <summary>Tray icon with the minimal menu: 保存先… / ショートカット… / 終了.</summary>
public sealed class TrayController : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private readonly Icon? _embeddedIcon;
    private IntPtr _hicon;

    public event Action? SaveFolderRequested;
    public event Action? HotkeySettingsRequested;
    public event Action? ExitRequested;

    public TrayController()
    {
        _menu = new ContextMenuStrip();

        var folderItem = new ToolStripMenuItem("保存先…");
        folderItem.Click += (_, _) => SaveFolderRequested?.Invoke();
        var hotkeyItem = new ToolStripMenuItem("ショートカット…");
        hotkeyItem.Click += (_, _) => HotkeySettingsRequested?.Invoke();
        var exitItem = new ToolStripMenuItem("終了");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu.Items.Add(folderItem);
        _menu.Items.Add(hotkeyItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _embeddedIcon = LoadEmbeddedIcon();
        _hicon = _embeddedIcon is null ? CreateIconHandle() : IntPtr.Zero;
        _icon = new NotifyIcon
        {
            Icon = _embeddedIcon ?? Icon.FromHandle(_hicon),
            Text = "Markdown保存ツール",
            ContextMenuStrip = _menu,
            Visible = true,
        };
    }

    public void UpdateTooltip(string text)
    {
        _icon.Text = text.Length > 63 ? text[..63] : text;
    }

    private static Icon? LoadEmbeddedIcon()
    {
        var assembly = typeof(TrayController).Assembly;
        using var stream = assembly.GetManifestResourceStream("MdSave.mdsave.ico");
        return stream is null ? null : new Icon(stream);
    }

    private static IntPtr CreateIconHandle()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var bg = new SolidBrush(Color.FromArgb(30, 120, 90));
            g.FillRectangle(bg, 0, 0, 32, 32);
            using var font = new Font("Segoe UI", 18f, FontStyle.Bold); // one-shot, disposed here
            using var fg = new SolidBrush(Color.White);
            var size = g.MeasureString("M", font);
            g.DrawString("M", font, fg, (32 - size.Width) / 2f, (32 - size.Height) / 2f);
        }
        return bmp.GetHicon();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _embeddedIcon?.Dispose();
        _menu.Dispose();
        if (_hicon != IntPtr.Zero)
        {
            DestroyIcon(_hicon);
            _hicon = IntPtr.Zero;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
