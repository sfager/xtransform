using System;

namespace XTransform.Ide.Services;

/// <summary>
/// What the HTML preview lets a page do. The page is a transformation result, possibly from a stylesheet the user did not write, so it
/// gets no scripts, cannot leave the preview, and cannot fetch anything: images and styles must be inline (<c>data:</c> URIs).
/// </summary>
internal static class HtmlPreviewPolicy
{
    /// <summary>The largest result the preview shows (the web control takes a page as one string of at most about 2 MB).</summary>
    internal const int MaxPreviewCharacters = 1_000_000;

    /// <summary>Whether the preview may navigate to <paramref name="uri"/>: only to the page it was given.</summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for <c>about:</c> and <c>data:</c> addresses.</returns>
    public static bool IsNavigationAllowed(string uri) => IsInline(uri);

    /// <summary>Whether the page may load <paramref name="uri"/> as an image, style, frame or other resource.</summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for <c>about:</c>, <c>data:</c> and <c>blob:</c> addresses.</returns>
    public static bool IsResourceAllowed(string uri) => IsInline(uri) || uri.StartsWith("blob:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a blocked link is one the user may be offered to open in the default browser.</summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for absolute <c>http:</c> and <c>https:</c> addresses.</returns>
    public static bool CanOpenExternally(string uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed) && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps);

    private static bool IsInline(string uri) =>
        uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
}
