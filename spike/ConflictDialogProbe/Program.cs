using MdSave.UI;

namespace ConflictDialogProbe;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var owner = new Form
        {
            // Large enough that the automated verifier can click the owned
            // dialog's title-bar X without leaving the target window bounds.
            ClientSize = new Size(520, 320),
            FormBorderStyle = FormBorderStyle.FixedSingle,
            ShowInTaskbar = true,
            StartPosition = FormStartPosition.CenterScreen,
            Text = "MdSave Probe Owner",
            TopMost = true,
        };
        owner.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "TopMost owner window (must remain behind the conflict dialog)",
            TextAlign = ContentAlignment.MiddleCenter,
        });

        owner.Shown += (_, _) => owner.BeginInvoke(() =>
        {
            var result = ConflictDialog.Show(owner, "existing.md");
            owner.Text = $"MdSave Probe - {result}";
            owner.Activate();
            owner.BringToFront();
        });

        Application.Run(owner);
    }
}
