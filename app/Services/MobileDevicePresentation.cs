using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Media;
using MvSticky.Cloud;

namespace MvSticky.Services;

public static class MobileDevicePresentation
{
    private static readonly Color[] DeviceCardColors =
    {
        Color.FromRgb(232, 247, 180), // lime yellow
        Color.FromRgb(198, 231, 255), // light blue
        Color.FromRgb(255, 225, 201),
        Color.FromRgb(232, 215, 255),
        Color.FromRgb(255, 221, 236),
        Color.FromRgb(210, 240, 225)
    };

    private static readonly Color[] DeviceBorderColors =
    {
        Color.FromRgb(176, 202, 72),
        Color.FromRgb(92, 165, 235),
        Color.FromRgb(235, 146, 96),
        Color.FromRgb(166, 126, 229),
        Color.FromRgb(228, 110, 166),
        Color.FromRgb(85, 170, 142)
    };

    public static string DetectDeviceName(CloudNoteDocument note)
    {
        if (note is null) return UiText.T("その他", "Other");

        if (!string.IsNullOrWhiteSpace(note.SourceDeviceName))
        {
            return note.SourceDeviceName.Trim();
        }

        var inferred = InferDeviceNameFromText(note.Title);
        if (!string.IsNullOrWhiteSpace(inferred))
        {
            return inferred;
        }

        inferred = InferDeviceNameFromText(note.Text);
        if (!string.IsNullOrWhiteSpace(inferred))
        {
            return inferred;
        }

        if (!string.IsNullOrWhiteSpace(note.TargetDeviceName))
        {
            return note.TargetDeviceName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(note.SourceClient))
        {
            return note.SourceClient.Trim();
        }

        return UiText.T("その他", "Other");
    }

    public static string InferDeviceNameFromText(string? text)
    {
        var normalized = Normalize(text);
        if (string.IsNullOrWhiteSpace(normalized)) return string.Empty;

        if (normalized.Contains("iphone") || normalized.Contains("ipad") || normalized.Contains("safari"))
        {
            return "iPhone / iPad Safari";
        }

        if (normalized.Contains("android") && normalized.Contains("chrome"))
        {
            return "Android Chrome";
        }

        if (normalized.Contains("android"))
        {
            return "Android";
        }

        if (normalized.Contains("iphone") || normalized.Contains("ipad"))
        {
            return "iPhone / iPad";
        }

        if (normalized.Contains("windows") || normalized.Contains("pc"))
        {
            return "Windows";
        }

        return string.Empty;
    }

    public static Brush GetDeviceCardBrush(string deviceName)
        => new SolidColorBrush(DeviceCardColors[GetDeviceIndex(deviceName)]);

    public static string GetDeviceNoteColor(string deviceName)
    {
        var color = DeviceCardColors[GetDeviceIndex(deviceName)];
        return $"#FF{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    public static Brush GetDeviceBorderBrush(string deviceName)
        => new SolidColorBrush(DeviceBorderColors[GetDeviceIndex(deviceName)]);

    public static Brush GetDeviceTabBrush(string deviceName)
    {
        var c = DeviceCardColors[GetDeviceIndex(deviceName)];
        return new SolidColorBrush(Color.FromArgb(220, c.R, c.G, c.B));
    }

    public static IReadOnlyList<string> BuildDeviceTabs(IEnumerable<CloudNoteDocument> notes)
        => notes.Select(DetectDeviceName)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

    private static int GetDeviceIndex(string? deviceName)
    {
        var key = string.IsNullOrWhiteSpace(deviceName) ? UiText.T("その他", "Other") : deviceName.Trim();
        var normalized = key.ToLowerInvariant();
        if (normalized.Contains("android") && normalized.Contains("chrome")) return 0;
        if (normalized.Contains("iphone") || normalized.Contains("ipad") || normalized.Contains("safari")) return 1;
        unchecked
        {
            var hash = 17;
            foreach (var ch in key)
            {
                hash = (hash * 31) + ch;
            }
            return (hash & 0x7fffffff) % DeviceCardColors.Length;
        }
    }

    private static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Replace('＿', '_').Trim().ToLowerInvariant();
}
