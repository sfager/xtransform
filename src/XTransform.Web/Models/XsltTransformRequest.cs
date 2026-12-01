namespace XTransform.Web.Models;

/// <summary>
/// Contains the XML source and XSLT stylesheet for a transformation.
/// </summary>
public sealed class XsltTransformRequest
{
    /// <summary>
    /// Gets or sets the XML source document.
    /// </summary>
    public string Xml { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the XSLT stylesheet.
    /// </summary>
    public string Xslt { get; set; } = string.Empty;
}
