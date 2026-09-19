namespace MdSave.UI;

/// <summary>Positions windows near a captured cursor position across monitors/DPI.</summary>
public static class WindowPlacement
{
    public static Point PlaceNearCursor(Point cursor, Size size)
    {
        try
        {
            var wa = Screen.FromPoint(cursor).WorkingArea;
            const int gapX = 24;
            const int gapY = 12;
            const int margin = 8;

            int x = cursor.X + gapX;
            int y = cursor.Y + gapY;

            // Flip to the left when overflowing to the right.
            if (x + size.Width > wa.Right - margin)
            {
                x = cursor.X - size.Width - gapX;
            }
            // Shift up when overflowing at the bottom.
            if (y + size.Height > wa.Bottom - margin)
            {
                y = cursor.Y - size.Height - gapY;
            }
            // Final clamp into the working area.
            x = Math.Max(wa.Left + margin, Math.Min(x, wa.Right - margin - size.Width));
            y = Math.Max(wa.Top + margin, Math.Min(y, wa.Bottom - margin - size.Height));
            return new Point(x, y);
        }
        catch
        {
            return cursor;
        }
    }
}
