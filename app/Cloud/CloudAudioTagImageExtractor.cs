using System;
using System.IO;
using System.Linq;

namespace MvSticky.Cloud;

internal static class CloudAudioTagImageExtractor
{
    internal sealed class TagImageResult
    {
        public byte[] Bytes { get; init; } = Array.Empty<byte>();
        public string ContentType { get; init; } = "image/jpeg";
        public string Extension { get; init; } = ".jpg";
    }

    public static TagImageResult? TryExtract(string path)
    {
        var bytes = TryReadId3v2AttachedPicture(path);
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        var (contentType, extension) = DetectImageFormat(bytes);
        return new TagImageResult
        {
            Bytes = bytes,
            ContentType = contentType,
            Extension = extension
        };
    }

    private static byte[]? TryReadId3v2AttachedPicture(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using var fs = File.OpenRead(path);
        Span<byte> header = stackalloc byte[10];
        if (fs.Read(header) != 10)
        {
            return null;
        }

        if (header[0] != (byte)'I' || header[1] != (byte)'D' || header[2] != (byte)'3')
        {
            return null;
        }

        var major = header[3];
        var tagSize = ReadSynchsafeInt(header.Slice(6, 4));
        if (tagSize <= 0 || tagSize > 32 * 1024 * 1024)
        {
            return null;
        }

        var tag = new byte[tagSize];
        var read = fs.Read(tag, 0, tag.Length);
        if (read <= 0)
        {
            return null;
        }

        var offset = 0;
        while (offset + 10 <= read)
        {
            var frameId = System.Text.Encoding.ASCII.GetString(tag, offset, 4);
            if (string.IsNullOrWhiteSpace(frameId) || frameId.All(c => c == '\0'))
            {
                break;
            }

            var frameSize = major == 4
                ? ReadSynchsafeInt(new ReadOnlySpan<byte>(tag, offset + 4, 4))
                : ReadBigEndianInt(new ReadOnlySpan<byte>(tag, offset + 4, 4));

            if (frameSize <= 0 || offset + 10 + frameSize > read)
            {
                break;
            }

            if (frameId == "APIC")
            {
                var picture = ExtractApicPayload(tag, offset + 10, frameSize);
                if (picture is not null)
                {
                    return picture;
                }
            }

            offset += 10 + frameSize;
        }

        return null;
    }

    private static byte[]? ExtractApicPayload(byte[] tag, int start, int length)
    {
        if (length < 8)
        {
            return null;
        }

        var pos = start + 1;
        var end = start + length;

        while (pos < end && tag[pos] != 0)
        {
            pos++;
        }
        pos++;

        if (pos >= end)
        {
            return null;
        }

        pos++;

        while (pos < end && tag[pos] != 0)
        {
            pos++;
        }
        pos++;

        if (pos >= end)
        {
            return null;
        }

        var imageLength = end - pos;
        var image = new byte[imageLength];
        Buffer.BlockCopy(tag, pos, image, 0, imageLength);
        return image;
    }

    private static (string ContentType, string Extension) DetectImageFormat(byte[] bytes)
    {
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
        {
            return ("image/png", ".png");
        }

        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return ("image/jpeg", ".jpg");
        }

        if (bytes.Length >= 6 && bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F')
        {
            return ("image/gif", ".gif");
        }

        if (bytes.Length >= 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P')
        {
            return ("image/webp", ".webp");
        }

        return ("image/jpeg", ".jpg");
    }

    private static int ReadSynchsafeInt(ReadOnlySpan<byte> bytes)
    {
        return ((bytes[0] & 0x7F) << 21) |
               ((bytes[1] & 0x7F) << 14) |
               ((bytes[2] & 0x7F) << 7) |
               (bytes[3] & 0x7F);
    }

    private static int ReadBigEndianInt(ReadOnlySpan<byte> bytes)
    {
        return (bytes[0] << 24) |
               (bytes[1] << 16) |
               (bytes[2] << 8) |
               bytes[3];
    }
}
