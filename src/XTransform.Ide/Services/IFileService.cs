using System.Text;

namespace XTransform.Ide.Services;

/// <summary>Reads and writes text files, remembering the encoding so a save keeps the file's byte-order mark (or lack of one).</summary>
internal interface IFileService
{
    /// <summary>Reads a text file.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The text and the encoding it was stored in.</returns>
    /// <exception cref="System.IO.IOException">The file cannot be read.</exception>
    public FileContent Read(string path);

    /// <summary>Writes <paramref name="text"/> to <paramref name="path"/>, replacing the file.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="text">The text.</param>
    /// <param name="encoding">The encoding to store it in.</param>
    /// <exception cref="System.IO.IOException">The file cannot be written.</exception>
    public void Write(string path, string text, Encoding encoding);

    /// <summary>When the file was last written, or <see langword="null"/> when it does not exist.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The time in UTC.</returns>
    public System.DateTime? GetLastWriteTimeUtc(string path);
}

/// <summary>The text of a file and the encoding it was read with.</summary>
/// <param name="Text">The decoded text.</param>
/// <param name="Encoding">The detected encoding (UTF-8 without a byte-order mark when the file has none).</param>
internal sealed record FileContent(string Text, Encoding Encoding);
