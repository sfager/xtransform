using System;
using System.IO;
using System.Text;

namespace XTransform.Ide.Services;

/// <summary>The default <see cref="IFileService"/>: local files, byte-order-mark detection, UTF-8 when there is none.</summary>
internal sealed class FileService : IFileService
{
    /// <inheritdoc />
    public FileContent Read(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Encoding encoding = Detect(bytes);
        int preamble = encoding.GetPreamble().Length;
        return new FileContent(encoding.GetString(bytes, preamble, bytes.Length - preamble), encoding);
    }

    /// <inheritdoc />
    public System.DateTime? GetLastWriteTimeUtc(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null;

    public void Write(string path, string text, Encoding encoding)
    {
        // File.WriteAllText writes the encoding's preamble, so a file that had a byte-order-mark keeps it.
        File.WriteAllText(path, text, encoding);
    }

    private static Encoding Detect(byte[] bytes)
    {
        if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0 && bytes[3] == 0)
        {
            return new UTF32Encoding(bigEndian: false, byteOrderMark: true);
        }

        if (bytes.Length >= 4 && bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0xFE && bytes[3] == 0xFF)
        {
            return new UTF32Encoding(bigEndian: true, byteOrderMark: true);
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return new UnicodeEncoding(bigEndian: true, byteOrderMark: true);
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    }
}
