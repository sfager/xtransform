using System.Collections.Generic;

namespace XTransform.Ide.Services;

/// <summary>What the IDE remembers between runs.</summary>
internal sealed class AppSettings
{
    /// <summary>Recently opened or saved files, most recent first.</summary>
    public List<string> RecentFiles { get; set; } = new List<string>();

    /// <summary>Whether editors wrap long lines.</summary>
    public bool WordWrap { get; set; }

    /// <summary>Expressions that evaluated in the XPath pane, most recent first.</summary>
    public List<string> XPathHistory { get; set; } = new List<string>();

    /// <summary>Where the main window was, or <see langword="null"/> for the default.</summary>
    public WindowSettings? Window { get; set; }
}

/// <summary>The main window's place on screen.</summary>
internal sealed class WindowSettings
{
    /// <summary>Left edge (the restored bounds when maximized).</summary>
    public double Left { get; set; }

    /// <summary>Top edge.</summary>
    public double Top { get; set; }

    /// <summary>Width.</summary>
    public double Width { get; set; }

    /// <summary>Height.</summary>
    public double Height { get; set; }

    /// <summary>Whether the window was maximized.</summary>
    public bool Maximized { get; set; }
}
