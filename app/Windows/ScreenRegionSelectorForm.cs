using System;
using System.Drawing;
using System.Windows.Forms;

namespace MvSticky.Windows;

public sealed class ScreenRegionSelectorForm : Form
{
    private Point _start;
    private Point _current;
    private bool _dragging;
    private readonly Bitmap? _desktopBackground;
    public Rectangle SelectedRegion { get; private set; }

    public ScreenRegionSelectorForm() : this(SystemInformation.VirtualScreen, captureBackground: true) { }

    internal ScreenRegionSelectorForm(Rectangle bounds, bool captureBackground)
    {
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        Bounds = bounds;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        BackColor = Color.Black;
        KeyPreview = true;

        // Capture/dim once before showing the overlay. An opaque background avoids
        // recompositing a full virtual-desktop layered window on every pointer move.
        if (captureBackground) _desktopBackground = CaptureBackground(bounds);
        if (_desktopBackground is null) Opacity = .28;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || _dragging) return;
        _start = _current = e.Location;
        _dragging = true;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging || _current == e.Location) return;
        var previous = Normalize(_start, _current);
        _current = e.Location;
        using var damage = CreateFrameDamage(previous, Normalize(_start, _current));
        // Only erase the old outline and draw the new one. No note enumeration,
        // screen capture, or full-screen invalidation belongs in this path.
        Invalidate(damage);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_dragging || e.Button != MouseButtons.Left) return;
        _dragging = false;
        _current = e.Location;
        Capture = false;
        var local = Normalize(_start, _current);
        SelectedRegion = new Rectangle(Left + local.X, Top + local.Y, local.Width, local.Height);
        DialogResult = DialogResult.OK;
        Close();
        // The caller checks note membership or captures the selected screen region
        // only after ShowDialog returns and this overlay is gone.
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture || !_dragging) return;
        var previous = Normalize(_start, _current);
        _dragging = false;
        using var damage = CreateFrameDamage(previous, Rectangle.Empty);
        Invalidate(damage);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Escape) return;
        _dragging = false;
        Capture = false;
        DialogResult = DialogResult.Cancel;
        Close();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (_desktopBackground is null) base.OnPaintBackground(e);
        else e.Graphics.DrawImageUnscaled(_desktopBackground, Point.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!_dragging) return;
        using var pen = new Pen(Color.White, 2);
        e.Graphics.DrawRectangle(pen, Normalize(_start, _current));
    }

    internal static Region CreateFrameDamage(Rectangle previous, Rectangle current)
    {
        var damage = new Region();
        damage.MakeEmpty();
        AddOutline(previous);
        AddOutline(current);
        return damage;

        void AddOutline(Rectangle frame)
        {
            const int margin = 3; // Covers the pen on both sides, including corners.
            damage.Union(new Rectangle(frame.Left - margin, frame.Top - margin, frame.Width + margin * 2, margin * 2));
            damage.Union(new Rectangle(frame.Left - margin, frame.Bottom - margin, frame.Width + margin * 2, margin * 2));
            damage.Union(new Rectangle(frame.Left - margin, frame.Top - margin, margin * 2, frame.Height + margin * 2));
            damage.Union(new Rectangle(frame.Right - margin, frame.Top - margin, margin * 2, frame.Height + margin * 2));
        }
    }

    private static Bitmap? CaptureBackground(Rectangle bounds)
    {
        Bitmap? bitmap = null;
        try
        {
            bitmap = new Bitmap(bounds.Width, bounds.Height);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            using var shade = new SolidBrush(Color.FromArgb(71, Color.Black));
            graphics.FillRectangle(shade, new Rectangle(Point.Empty, bounds.Size));
            return bitmap;
        }
        catch
        {
            bitmap?.Dispose();
            return null;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _desktopBackground?.Dispose();
        base.Dispose(disposing);
    }

    private static Rectangle Normalize(Point a, Point b) => Rectangle.FromLTRB(
        Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
}
