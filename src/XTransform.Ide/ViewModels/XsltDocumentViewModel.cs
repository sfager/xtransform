using System.Text;

namespace XTransform.Ide.ViewModels;

/// <summary>An XSLT stylesheet.</summary>
internal sealed class XsltDocumentViewModel : DocumentViewModel
{
    /// <summary>Creates an XSLT document.</summary>
    /// <param name="untitledName">The name shown while the document has no file.</param>
    /// <param name="filePath">The file the text came from, or <see langword="null"/>.</param>
    /// <param name="text">The initial text.</param>
    /// <param name="encoding">The encoding to save with.</param>
    public XsltDocumentViewModel(string untitledName, string? filePath, string text, Encoding encoding)
        : base(untitledName, filePath, text, encoding)
    {
    }

    /// <inheritdoc />
    public override DocumentKind Kind => DocumentKind.Xslt;
}
