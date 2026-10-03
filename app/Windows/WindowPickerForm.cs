using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MvSticky.Windows;

/// <summary>
/// Lets the user choose a visible top-level window by hovering it and clicking once.
/// The full-screen transparent overlay only draws the current target frame; Esc cancels.
/// </summary>
public sealed class WindowPickerForm : Form
{
    private IntPtr _targetHwnd;
    private Rectangle _targetBounds;
    private string _targetTitle = string.Empty;
    private Point _cursorScreenPoint;

    public IntPtr SelectedHwnd { get; private set; }
    public Rectangle SelectedBounds { get; private set; }
    public string SelectedTitle { get; private set; } = string.Empty;

    public WindowPickerForm()
    {
        var bounds = SystemInformation.VirtualScreen;
        Bounds = bounds;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Cursor = Cursors.Hand;
        BackColor = Color.Black;
        BackgroundImage = CaptureVirtualDesktop(bounds);
        BackgroundImageLayout = ImageLayout.None;

        MouseMove += (_, e) =>
        {
            _cursorScreenPoint = PointToScreen(e.Location);
            UpdateTarget(_cursorScreenPoint);
            Invalidate();
        };
        MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || _targetHwnd == IntPtr.Zero)
            {
                return;
            }

            SelectedHwnd = _targetHwnd;
            SelectedBounds = _targetBounds;
            SelectedTitle = _targetTitle;
            DialogResult = DialogResult.OK;
            Close();
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
        Shown += (_, _) =>
        {
            Activate();
            Focus();
            _cursorScreenPoint = Cursor.Position;
            UpdateTarget(_cursorScreenPoint);
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            BackgroundImage?.Dispose();
            BackgroundImage = null;
        }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        DrawCursorTip(e.Graphics);
        if (_targetHwnd == IntPtr.Zero || _targetBounds.Width <= 0 || _targetBounds.Height <= 0)
        {
            return;
        }

        var local = new Rectangle(
            _targetBounds.Left - Left,
            _targetBounds.Top - Top,
            _targetBounds.Width,
            _targetBounds.Height);

        using var pen = new Pen(Color.FromArgb(255, 255, 145, 32), 4f);
        e.Graphics.DrawRectangle(pen, local.X + 2, local.Y + 2, Math.Max(1, local.Width - 5), Math.Max(1, local.Height - 5));

        var label = string.IsNullOrWhiteSpace(_targetTitle)
            ? "クリックでこのウィンドを選択 / Escでキャンセル"
            : $"{_targetTitle}  —  クリックで選択 / Escでキャンセル";
        using var font = new Font("Yu Gothic UI", 11f, FontStyle.Bold, GraphicsUnit.Point);
        var textSize = e.Graphics.MeasureString(label, font);
        var labelRect = new RectangleF(
            Math.Max(4, local.Left + 8),
            Math.Max(4, local.Top + 8),
            Math.Min(Math.Max(220, textSize.Width + 18), Math.Max(220, local.Width - 16)),
            textSize.Height + 10);
        using var background = new SolidBrush(Color.FromArgb(225, 28, 30, 34));
        using var foreground = new SolidBrush(Color.White);
        e.Graphics.FillRectangle(background, labelRect);
        e.Graphics.DrawString(label, font, foreground, labelRect.X + 9, labelRect.Y + 5);
    }

    private void DrawCursorTip(Graphics graphics)
    {
        if (_cursorScreenPoint == Point.Empty)
        {
            return;
        }

        const string tip = "ウィンドを指定";
        var localCursor = new Point(_cursorScreenPoint.X - Left, _cursorScreenPoint.Y - Top);
        using var font = new Font("Yu Gothic UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        var size = graphics.MeasureString(tip, font);
        const float padX = 9f;
        const float padY = 5f;
        const float gap = 18f;

        var x = localCursor.X + gap;
        var y = localCursor.Y + gap;
        var width = size.Width + padX * 2;
        var height = size.Height + padY * 2;

        if (x + width > ClientSize.Width - 4)
        {
            x = Math.Max(4, localCursor.X - gap - width);
        }
        if (y + height > ClientSize.Height - 4)
        {
            y = Math.Max(4, localCursor.Y - gap - height);
        }

        var rect = new RectangleF(x, y, width, height);
        using var background = new SolidBrush(Color.FromArgb(235, 255, 248, 224));
        using var border = new Pen(Color.FromArgb(245, 72, 72, 72), 1.5f);
        using var foreground = new SolidBrush(Color.FromArgb(255, 24, 24, 24));
        graphics.FillRectangle(background, rect);
        graphics.DrawRectangle(border, rect.X, rect.Y, rect.Width, rect.Height);
        graphics.DrawString(tip, font, foreground, rect.X + padX, rect.Y + padY);
    }


    private static Bitmap? CaptureVirtualDesktop(Rectangle bounds)
    {
        try
        {
            var bitmap = new Bitmap(bounds.Width, bounds.Height);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private void UpdateTarget(Point screenPoint)
    {
        var next = FindTopLevelWindowAt(screenPoint, Handle);
        Rectangle nextBounds = Rectangle.Empty;
        string nextTitle = string.Empty;
        if (next != IntPtr.Zero && GetWindowRect(next, out var rect))
        {
            nextBounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            nextTitle = GetWindowTitle(next);
        }

        if (next == _targetHwnd && nextBounds == _targetBounds && string.Equals(nextTitle, _targetTitle, StringComparison.Ordinal))
        {
            return;
        }

        _targetHwnd = next;
        _targetBounds = nextBounds;
        _targetTitle = nextTitle;
        Invalidate();
    }

    private static IntPtr FindTopLevelWindowAt(Point point, IntPtr pickerHwnd)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (hwnd == pickerHwnd || !IsWindowVisible(hwnd) || IsIconic(hwnd))
            {
                return true;
            }

            if (!GetWindowRect(hwnd, out var rect) || rect.Right <= rect.Left || rect.Bottom <= rect.Top)
            {
                return true;
            }

            if (point.X < rect.Left || point.X >= rect.Right || point.Y < rect.Top || point.Y >= rect.Bottom)
            {
                return true;
            }

            var exStyle = GetWindowLongPtr(hwnd, GwlExstyle).ToInt64();
            if ((exStyle & WsExToolwindow) != 0)
            {
                return true;
            }

            found = hwnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private static string GetWindowTitle(IntPtr hwnd)
    {
        var length = GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        var buffer = new StringBuilder(Math.Min(length + 1, 1024));
        _ = GetWindowText(hwnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private const int GwlExstyle = -20;
    private const long WsExToolwindow = 0x00000080L;

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);

    private static IntPtr GetWindowLongPtr(IntPtr hwnd, int index) => IntPtr.Size == 8
        ? GetWindowLongPtr64(hwnd, index)
        : new IntPtr(GetWindowLong32(hwnd, index));

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr hwnd, int index);
}
