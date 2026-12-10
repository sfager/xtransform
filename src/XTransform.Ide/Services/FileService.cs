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
        if (bytes is [0xFF, 0xFE, 0, 0, ..])
        {
            return new UTF32Encoding(bigEndian: false, byteOrderMark: true);
        }

        if (bytes is [0, 0, 0xFE, 0xFF, ..])
        {
            return new UTF32Encoding(bigEndian: true, byteOrderMark: true);
        }

        if (bytes is [0xEF, 0xBB, 0xBF, ..])
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        }

        if (bytes is [0xFF, 0xFE, ..])
        {
            return new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
        }

        if (bytes is [0xFE, 0xFF, ..])
        {
            return new UnicodeEncoding(bigEndian: true, byteOrderMark: true);
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    }
}
