namespace XTransform.Service;

/// <summary>
/// Provides XML transformation operations using XSLT stylesheets.
/// </summary>
public interface IXsltService
{
    /// <summary>
    /// Transforms XML using the supplied XSLT stylesheet.
    /// </summary>
    /// <param name="xml">The XML document to transform.</param>
    /// <param name="xslt">The XSLT stylesheet to apply.</param>
    /// <returns>The transformed XML document.</returns>
    public string Transform(string xml, string xslt);
}