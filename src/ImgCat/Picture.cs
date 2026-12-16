using SharpAstro.Codecs;

namespace ImgCat;

/// <summary>A decoded image file: 8-bit RGBA, row-major, and the file's time when it was read.</summary>
internal sealed record Picture(string Path, DateTime Written, int Width, int Height, byte[] Pixels)
{
    public static DateTime WrittenAt(string path) => File.GetLastWriteTimeUtc(path);

    /// <summary>Reads and decodes <paramref name="path"/>; null with the reason where it cannot. Never throws for a bad file.</summary>
    public static Picture? Load(string path, out string why)
    {
        try
        {
            var written = WrittenAt(path);
            byte[] bytes;
            // Shared with a writer: the program that makes the image may still hold it.
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bytes = new byte[file.Length];
                file.ReadExactly(bytes);
            }

            if (!ImageCodecs.TryReadInfo(bytes, out var info))
            {
                why = "not an image this can read";
                return null;
            }

            if ((long)info.Width * info.Height * 4 > Array.MaxLength)
            {
                why = $"{info.Width}x{info.Height} is too large";
                return null;
            }

            var pixels = new byte[info.Width * info.Height * 4];
            if (!ImageCodecs.TryDecodeIntoRgba8(bytes, pixels))
            {
                why = "damaged, or still being written";
                return null;
            }

            why = "";
            return new Picture(path, written, info.Width, info.Height, pixels);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            why = ex.Message;
            return null;
        }
    }
}
