namespace MdSave;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\ClipToMd.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("ClipToMd はすでに起動しています。", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new AppContext());
        }
        catch (Exception ex)
        {
            MessageBox.Show($"起動に失敗しました:\n{ex.Message}", "ClipToMd",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
