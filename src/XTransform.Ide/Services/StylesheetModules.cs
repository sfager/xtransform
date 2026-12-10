using System;
using System.IO;

namespace XTransform.Ide.Services;

/// <summary>Tells which stylesheet module a position belongs to.</summary>
internal static class StylesheetModules
{
    /// <summary>
    /// A position in the principal stylesheet text has no module of its own (or the module is the stylesheet's file); that is reported as
    /// <see langword="null"/> so it points at the stylesheet being edited. Anything else is the module that was included or imported.
    /// </summary>
    /// <param name="moduleUri">The module URI the engine reported, or <see langword="null"/>.</param>
    /// <param name="stylesheetPath">The principal stylesheet's file, or <see langword="null"/> when it has none.</param>
    /// <returns>The module URI, or <see langword="null"/> for the principal stylesheet.</returns>
    public static string? Of(string? moduleUri, string? stylesheetPath)
    {
        if (moduleUri is null || SamePath(moduleUri, stylesheetPath))
        {
            return null;
        }

        return moduleUri;
    }

    /// <summary>A key that is the same for the same file however it is spelled: the empty string for the principal stylesheet, else its full local path.</summary>
    /// <param name="moduleUri">The module URI the engine reported, or <see langword="null"/>.</param>
    /// <param name="stylesheetPath">The principal stylesheet's file, or <see langword="null"/>.</param>
    /// <returns>The key.</returns>
    public static string KeyOf(string? moduleUri, string? stylesheetPath)
    {
        string? module = Of(moduleUri, stylesheetPath);
        return module is null ? string.Empty : LocalPath(module);
    }

    private static bool SamePath(string moduleUri, string? path)
    {
        if (path is null)
        {
            return false;
        }

        return string.Equals(Path.GetFullPath(LocalPath(moduleUri)), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
    }

    private static string LocalPath(string moduleUri) =>
        Uri.TryCreate(moduleUri, UriKind.Absolute, out Uri? uri) && uri.IsFile ? Path.GetFullPath(uri.LocalPath) : moduleUri;
}
