using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>An XML document.</summary>
internal sealed partial class XmlDocumentViewModel : DocumentViewModel
{
    [ObservableProperty]
    private DocumentViewMode _viewMode;

    /// <summary>Creates an XML document.</summary>
    /// <param name="untitledName">The name shown while the document has no file.</param>
    /// <param name="filePath">The file the text came from, or <see langword="null"/>.</param>
    /// <param name="text">The initial text.</param>
    /// <param name="encoding">The encoding to save with.</param>
    /// <param name="services">The services the document uses.</param>
    public XmlDocumentViewModel(string untitledName, string? filePath, string text, Encoding encoding, DocumentServices services)
        : base(untitledName, filePath, text, encoding, services)
    {
        Grid = new XmlGridViewModel(services.Scheduler, this);
    }

    /// <inheritdoc />
    public override DocumentKind Kind => DocumentKind.Xml;

    /// <summary>The table view of this document; it works only while <see cref="ViewMode"/> is <see cref="DocumentViewMode.Grid"/>.</summary>
    public XmlGridViewModel Grid { get; }

    partial void OnViewModeChanged(DocumentViewMode value) => Grid.IsActive = value == DocumentViewMode.Grid;
}
