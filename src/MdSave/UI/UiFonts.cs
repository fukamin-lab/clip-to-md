namespace MdSave.UI;

/// <summary>
/// Process-lifetime font cache. Fonts assigned to controls are not disposed by
/// WinForms; recreating them per window leaks GDI handles over long sessions.
/// </summary>
internal static class UiFonts
{
    public static readonly Font Base = new("Yu Gothic UI", 10f);
    public static readonly Font Input = new("Yu Gothic UI", 11f);
    public static readonly Font Small = new("Yu Gothic UI", 8.5f);
}
