using System;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;

namespace MvSticky.Services;

internal static class DisplayBoundsService
{
    private static readonly IntPtr PerMonitorAwareV2 = new(-4);

    // Screen.Bounds can mix virtualized dimensions with desktop positions on
    // scaled displays. EnumDisplaySettings returns physical pixels throughout.
    internal static Rectangle GetPhysicalBounds(Screen screen)
    {
        var mode = new DisplayMode { Size = (ushort)Marshal.SizeOf<DisplayMode>() };
        if (EnumDisplaySettings(screen.DeviceName, -1, ref mode) &&
            mode.Width > 0 && mode.Height > 0)
        {
            return new Rectangle(mode.X, mode.Y, mode.Width, mode.Height);
        }

        return screen.Bounds;
    }

    // StickyNote.Left/Top use WPF's virtual desktop coordinates: monitor origins
    // remain physical desktop coordinates, while offsets and sizes are DIPs.
    // Derive that hybrid rectangle explicitly so the result does not depend on
    // the process/thread DPI-awareness mode used by Screen.Bounds.
    internal static RectangleF GetNoteCoordinateBounds(Screen screen)
    {
        var physical = GetPhysicalBounds(screen);
        var (scaleX, scaleY) = GetMonitorScale(physical);
        return new RectangleF(
            physical.Left,
            physical.Top,
            (float)(physical.Width / scaleX),
            (float)(physical.Height / scaleY));
    }

    private static (double X, double Y) GetMonitorScale(Rectangle physicalBounds)
    {
        var previousContext = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            var point = new NativePoint(physicalBounds.Left + 1, physicalBounds.Top + 1);
            var monitor = MonitorFromPoint(point, 2); // MONITOR_DEFAULTTONEAREST
            if (monitor != IntPtr.Zero &&
                GetDpiForMonitor(monitor, 0, out var dpiX, out var dpiY) == 0 &&
                dpiX > 0 && dpiY > 0)
            {
                return (dpiX / 96.0, dpiY / 96.0);
            }
        }
        finally
        {
            if (previousContext != IntPtr.Zero)
            {
                SetThreadDpiAwarenessContext(previousContext);
            }
        }

        return (1.0, 1.0);
    }

    [DllImport("user32.dll", EntryPoint = "EnumDisplaySettingsW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettings(string deviceName, int modeNumber, ref DisplayMode mode);

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativePoint
    {
        public NativePoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public readonly int X;
        public readonly int Y;
    }

    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DisplayMode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(76)] public int X;
        [FieldOffset(80)] public int Y;
        [FieldOffset(172)] public int Width;
        [FieldOffset(176)] public int Height;
    }
}
