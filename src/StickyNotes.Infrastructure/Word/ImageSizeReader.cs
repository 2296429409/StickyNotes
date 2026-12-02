namespace StickyNotes.Infrastructure.Word;

/// <summary>不依赖图像库的 PNG/JPEG 尺寸探测。</summary>
internal static class ImageSizeReader
{
    public static (int Width, int Height) Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var header = new byte[32];
            var read = stream.Read(header, 0, header.Length);

            if (read >= 24 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
            {
                var width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                var height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                return (Math.Max(width, 1), Math.Max(height, 1));
            }

            if (read >= 2 && header[0] == 0xFF && header[1] == 0xD8)
            {
                stream.Position = 2;
                while (true)
                {
                    var prefix = stream.ReadByte();
                    if (prefix < 0)
                    {
                        break;
                    }

                    if (prefix != 0xFF)
                    {
                        continue;
                    }

                    var marker = stream.ReadByte();
                    if (marker < 0)
                    {
                        break;
                    }

                    if (marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7))
                    {
                        continue;
                    }

                    var high = stream.ReadByte();
                    var low = stream.ReadByte();
                    if (high < 0 || low < 0)
                    {
                        break;
                    }

                    var length = (high << 8) | low;

                    if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                    {
                        var data = new byte[5];
                        if (stream.Read(data, 0, 5) < 5)
                        {
                            break;
                        }

                        var height = (data[1] << 8) | data[2];
                        var width = (data[3] << 8) | data[4];
                        return (Math.Max(width, 1), Math.Max(height, 1));
                    }

                    stream.Seek(length - 2, SeekOrigin.Current);
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return (600, 400);
    }
}
