using MdSave.UI;
using Xunit;

namespace MdSave.Tests;

public sealed class ConflictDialogTests
{
    [Theory]
    [InlineData(ConflictChoice.Replace)]
    [InlineData(ConflictChoice.Rename)]
    [InlineData(ConflictChoice.KeepBoth)]
    [InlineData(ConflictChoice.Cancel)]
    public void Choice_IsRetainedUntilDialogIsRead(ConflictChoice choice)
    {
        using var dialog = new ConflictDialog("existing.md");

        dialog.Choose(choice);

        Assert.Equal(choice, dialog.Choice);
    }

    [Fact]
    public void TopMostOwner_IsMirroredByConflictDialog()
    {
        using var dialog = new ConflictDialog("existing.md", topMost: true);

        Assert.True(dialog.TopMost);
        Assert.False(dialog.ShowInTaskbar);
        Assert.Equal(FormStartPosition.CenterParent, dialog.StartPosition);
        Assert.Equal("ClipToMd - 同名ファイル", dialog.Text);
    }

    [Fact]
    public void Actions_HaveThreeUnclippedButtons_AndNoCancelButton()
    {
        using var dialog = new ConflictDialog("existing.md");
        dialog.CreateControl();
        dialog.PerformLayout();

        var buttons = dialog.Controls
            .OfType<FlowLayoutPanel>()
            .Single()
            .Controls
            .OfType<Button>()
            .ToArray();

        Assert.Equal(new[] { "置き換える", "名前を変更", "両方保持" }, buttons.Select(b => b.Text));
        Assert.DoesNotContain(buttons, b => b.Text == "キャンセル");
        Assert.All(buttons, b => Assert.True(b.Width >= b.PreferredSize.Width));
    }

    [Fact]
    public void ClosingWithTitleBarX_DefaultsToCancel()
    {
        using var dialog = new ConflictDialog("existing.md");

        dialog.Close();

        Assert.Equal(ConflictChoice.Cancel, dialog.Choice);
    }
}
