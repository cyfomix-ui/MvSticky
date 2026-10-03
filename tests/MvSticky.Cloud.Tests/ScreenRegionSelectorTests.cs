using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using MvSticky.Windows;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class ScreenRegionSelectorTests
{
    [Fact]
    public void RegionIsCommittedOnlyOnLeftReleaseUsingTheFinalPoint() => RunSta(() =>
    {
        using var form = new ScreenRegionSelectorForm(new Rectangle(-1000, -500, 320, 240), false);
        Send(form, "OnMouseDown", MouseButtons.Left, 200, 180);
        Send(form, "OnMouseMove", MouseButtons.Left, 120, 90);
        Assert.Equal(Rectangle.Empty, form.SelectedRegion);
        Assert.Equal(DialogResult.None, form.DialogResult);
        Send(form, "OnMouseUp", MouseButtons.Right, 120, 90);
        Assert.Equal(DialogResult.None, form.DialogResult);
        Send(form, "OnMouseUp", MouseButtons.Left, 100, 70);
        Assert.Equal(new Rectangle(-900, -430, 100, 110), form.SelectedRegion);
        Assert.Equal(DialogResult.OK, form.DialogResult);
    });

    [Fact]
    public void EscapeCancelsWithoutCommittingTheRegion() => RunSta(() =>
    {
        using var form = new ScreenRegionSelectorForm(new Rectangle(0, 0, 320, 240), false);
        Send(form, "OnMouseDown", MouseButtons.Left, 20, 20);
        Send(form, "OnMouseMove", MouseButtons.Left, 200, 160);
        typeof(ScreenRegionSelectorForm).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(form, new object[] { new KeyEventArgs(Keys.Escape) });
        Assert.Equal(DialogResult.Cancel, form.DialogResult);
        Assert.Equal(Rectangle.Empty, form.SelectedRegion);
    });

    [Theory]
    [InlineData(30, 40, 170, 100, 60, 70, 160, 120)]
    [InlineData(30, 40, 170, 100, 30, 40, 50, 30)]
    [InlineData(80, 60, 0, 0, 20, 20, 60, 40)]
    public void PartialRepaintMatchesFullRepaintWithoutLeavingOldOutline(
        int x, int y, int width, int height, int nextX, int nextY, int nextWidth, int nextHeight)
    {
        var previous = new Rectangle(x, y, width, height);
        var current = new Rectangle(nextX, nextY, nextWidth, nextHeight);
        using var partial = new Bitmap(320, 240);
        using var full = new Bitmap(320, 240);
        using var pen = new Pen(Color.White, 2);
        using (var graphics = Graphics.FromImage(partial))
        {
            graphics.Clear(Color.DarkSlateGray);
            graphics.DrawRectangle(pen, previous);
            using var damage = ScreenRegionSelectorForm.CreateFrameDamage(previous, current);
            graphics.SetClip(damage, CombineMode.Replace);
            using var background = new SolidBrush(Color.DarkSlateGray);
            graphics.FillRectangle(background, 0, 0, 320, 240);
            graphics.DrawRectangle(pen, current);
        }
        using (var graphics = Graphics.FromImage(full))
        {
            graphics.Clear(Color.DarkSlateGray);
            graphics.DrawRectangle(pen, current);
        }
        for (var row = 0; row < 240; row++)
            for (var column = 0; column < 320; column++)
                Assert.Equal(full.GetPixel(column, row), partial.GetPixel(column, row));
    }

    [Fact]
    public void LargeMultiMonitorDragInvalidatesOnlyASmallFractionOfTheDesktop()
    {
        using var damage = ScreenRegionSelectorForm.CreateFrameDamage(
            new Rectangle(20, 20, 6000, 1500), new Rectangle(20, 20, 6010, 1510));
        using var transform = new Matrix();
        var area = damage.GetRegionScans(transform).Sum(rect => (double)rect.Width * rect.Height);
        Assert.True(area < 7680.0 * 2160 * .02, $"Repaint area: {area}");
        Assert.False(damage.IsVisible(3000, 750));
    }

    private static void Send(ScreenRegionSelectorForm form, string method, MouseButtons button, int x, int y) =>
        typeof(ScreenRegionSelectorForm).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(form, new object[] { new MouseEventArgs(button, 1, x, y, 0) });

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
