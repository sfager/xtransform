using System;
using System.Collections.Generic;
using System.IO;

namespace XTransform.Ide.Services;

/// <summary>
/// What the HTML preview lets a page do. The page is a transformation result, possibly from a stylesheet the user did not write, so it
/// gets no scripts, cannot leave the preview, and cannot use the network. The page is served from a private address
/// (<see cref="PageUrl"/>), and images, styles and fonts it names with a relative address may be read from the folders next to the stylesheet
/// and the source document (<see cref="ResolveLocalFile"/>), and from nowhere else.
/// </summary>
internal static class HtmlPreviewPolicy
{
    /// <summary>The largest result the preview shows (the web control takes a page as one string of at most about 2 MB).</summary>
    internal const int MaxPreviewCharacters = 1_000_000;

    /// <summary>The private host the preview page and its local files are served from; the address is never looked up on the network.</summary>
    internal const string PageHost = "xtransform-preview.invalid";

    /// <summary>The address of the page itself.</summary>
    internal const string PageUrl = "https://" + PageHost + "/";

    private static readonly char[] s_separators = { '/', '\\' };

    /// <summary>The largest local file the preview will load.</summary>
    internal const long MaxLocalFileBytes = 10 * 1024 * 1024;

    /// <summary>Whether the preview may navigate to <paramref name="uri"/>: only to the page it was given.</summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for <c>about:</c> and <c>data:</c> addresses, the page itself and a place within it (<c>#section</c>).</returns>
    public static bool IsNavigationAllowed(string uri) =>
        IsInline(uri) || string.Equals(uri, PageUrl, StringComparison.OrdinalIgnoreCase) || uri.StartsWith(PageUrl + "#", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the page may load <paramref name="uri"/> as an image, style, frame or other resource.</summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for <c>about:</c>, <c>data:</c> and <c>blob:</c> addresses.</returns>
    public static bool IsResourceAllowed(string uri) => IsInline(uri) || uri.StartsWith("blob:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a blocked link is one the user may be offered to open in the default browser.</summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for absolute <c>http:</c> and <c>https:</c> addresses.</returns>
    public static bool CanOpenExternally(string uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed) && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps);

    /// <summary>The media type of a local file the preview may load, or <see langword="null"/> when its kind is not allowed (only images, style sheets and fonts).</summary>
    /// <param name="path">The file name or path.</param>
    /// <returns>The media type.</returns>
    public static string? MimeTypeOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".ico" => "image/x-icon",
        ".svg" => "image/svg+xml",
        ".css" => "text/css",
        ".woff" => "font/woff",
        ".woff2" => "font/woff2",
        ".ttf" => "font/ttf",
        ".otf" => "font/otf",
        _ => null,
    };

    /// <summary>
    /// Finds the file a relative address in the page stands for: below one of <paramref name="folders"/> (the first that has it wins), of an allowed
    /// kind (<see cref="MimeTypeOf"/>), not larger than <see cref="MaxLocalFileBytes"/>, and reached without leaving the folder (no <c>..</c>, no
    /// drive or network path, no link that points outside).
    /// </summary>
    /// <param name="folders">The folders to look in, in order.</param>
    /// <param name="requestUri">The address the page asked for.</param>
    /// <returns>The full path, or <see langword="null"/> when nothing may be served.</returns>
    public static string? ResolveLocalFile(IReadOnlyList<string> folders, string requestUri)
    {
        if (!Uri.TryCreate(requestUri, UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(uri.Host, PageHost, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string decoded = Uri.UnescapeDataString(uri.AbsolutePath);
        string[] segments = decoded.Split(s_separators, StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || MimeTypeOf(segments[segments.Length - 1]) is null)
        {
            return null;
        }

        char[] invalid = Path.GetInvalidFileNameChars();
        foreach (string segment in segments)
        {
            if (segment == "." || segment == ".." || segment.IndexOfAny(invalid) >= 0 || segment.TrimEnd(' ', '.').Length == 0)
            {
                return null;
            }
        }

        string relative = string.Join(Path.DirectorySeparatorChar.ToString(), segments);
        foreach (string folder in folders)
        {
            string? found = FindIn(folder, relative);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static string? FindIn(string folder, string relative)
    {
        try
        {
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(Path.Combine(root, relative));
            if (!candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(candidate))
            {
                return null;
            }

            FileInfo file = new FileInfo(candidate);
            return file.Length <= MaxLocalFileBytes && StaysInside(file, root) ? candidate : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // A link (symbolic link or junction) on the way, from the file up to the folder, must lead to somewhere inside the folder too.
    private static bool StaysInside(FileInfo file, string root)
    {
        FileSystemInfo? current = file;
        while (current is not null && (current.FullName + Path.DirectorySeparatorChar).Length > root.Length)
        {
            if (current.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                FileSystemInfo? target = current.ResolveLinkTarget(returnFinalTarget: true);
                if (target is null || !target.FullName.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            current = current is FileInfo f ? f.Directory : ((DirectoryInfo)current).Parent;
        }

        return true;
    }

    private static bool IsInline(string uri) =>
        uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
}
