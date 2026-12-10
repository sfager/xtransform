using System.Collections.Generic;

namespace XTransform.Ide.Services;

/// <summary>What the IDE remembers between runs.</summary>
internal sealed class AppSettings
{
    /// <summary>Recently opened or saved files, most recent first.</summary>
    public List<string> RecentFiles { get; set; } = new List<string>();

    /// <summary>Whether editors wrap long lines.</summary>
    public bool WordWrap { get; set; }

    /// <summary>Whether HTML results are shown as a rendered page rather than as source text.</summary>
    public bool PreviewHtml { get; set; }

    /// <summary>Whether the HTML preview may read images, styles and fonts from the folders of the stylesheet and the source.</summary>
    public bool PreviewLocalFiles { get; set; } = true;

    /// <summary>Expressions that evaluated in the XPath pane, most recent first.</summary>
    public List<string> XPathHistory { get; set; } = new List<string>();

    /// <summary>Schemas chosen with XML > Assign Schema, per file, most recently assigned last.</summary>
    public List<SchemaAssignment> SchemaAssignments { get; set; } = new List<SchemaAssignment>();

    /// <summary>Breakpoints set in stylesheets, per file, most recently changed last.</summary>
    public List<BreakpointSet> BreakpointSets { get; set; } = new List<BreakpointSet>();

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

/// <summary>The schemas the user chose for one XML file.</summary>
internal sealed class SchemaAssignment
{
    /// <summary>The XML file's full path.</summary>
    public string Document { get; set; } = string.Empty;

    /// <summary>The XSD files chosen for it.</summary>
    public List<string> Schemas { get; set; } = new List<string>();
}

/// <summary>The breakpoints of one stylesheet file.</summary>
internal sealed class BreakpointSet
{
    /// <summary>The stylesheet's full path.</summary>
    public string Document { get; set; } = string.Empty;

    /// <summary>The 1-based lines with a breakpoint.</summary>
    public List<int> Lines { get; set; } = new List<int>();

    /// <summary>The conditions (XPath expressions) of some of those lines, by line.</summary>
    public Dictionary<int, string> Conditions { get; set; } = new Dictionary<int, string>();

    /// <summary>A hash of the text the lines were set in; the lines are used again only when the file still has that text.</summary>
    public string TextHash { get; set; } = string.Empty;
}
