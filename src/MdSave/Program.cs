namespace MdSave;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\MdSave.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("MdSave はすでに起動しています。", "MdSave",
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
            MessageBox.Show($"起動に失敗しました:\n{ex.Message}", "MdSave",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
