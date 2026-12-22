namespace MdSave.Core;

/// <summary>
/// Minimal append-only diagnostics log at %APPDATA%\ClipToMd\clip-to-md.log.
/// The on-demand mode has no visible surface when something goes wrong
/// before the mini window opens, so silent paths record what happened
/// here. Never logs selected or clipboard content.
/// </summary>
public static class AppLog
{
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ClipToMd");
                Directory.CreateDirectory(dir);
                File.AppendAllText(
                    Path.Combine(dir, "clip-to-md.log"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [pid {Environment.ProcessId}] {message}\n");
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }
}
