using System;
using System.IO;

namespace XTransform.Ide.Services;

/// <summary>Appends unexpected exceptions to a log file so a crash report has something to attach.</summary>
internal sealed class ErrorLog
{
    private readonly string _path;

    /// <summary>Creates the log.</summary>
    /// <param name="path">The log file.</param>
    public ErrorLog(string path) => _path = path;

    /// <summary>The default log file, beside the settings.</summary>
    public static string DefaultPath => Path.Combine(JsonSettingsService.DefaultFolder, "error.log");

    /// <summary>The log file.</summary>
    public string FilePath => _path;

    /// <summary>Appends the exception with a time stamp. Never throws.</summary>
    /// <param name="source">Where it was caught.</param>
    /// <param name="exception">What was thrown.</param>
    /// <returns><see langword="true"/> when it was written.</returns>
    public bool Write(string source, Exception exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.AppendAllText(_path, DateTime.UtcNow.ToString("u", System.Globalization.CultureInfo.InvariantCulture) + " [" + source + "]" + Environment.NewLine + exception + Environment.NewLine + Environment.NewLine);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
