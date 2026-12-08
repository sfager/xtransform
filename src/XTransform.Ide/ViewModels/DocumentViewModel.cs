using System;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace XTransform.Ide.ViewModels;

/// <summary>An open document: its text, where it lives on disk and whether it has unsaved changes.</summary>
internal abstract partial class DocumentViewModel : ObservableObject
{
    private readonly string _untitledName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(Name))]
    private string? _filePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private bool _isDirty;

    [ObservableProperty]
    private string _text;

    /// <summary>Creates a document. It starts clean: the initial text is not an edit.</summary>
    /// <param name="untitledName">The name shown while the document has no file.</param>
    /// <param name="filePath">The file the text came from, or <see langword="null"/> for a new document.</param>
    /// <param name="text">The initial text.</param>
    /// <param name="encoding">The encoding to save with.</param>
    protected DocumentViewModel(string untitledName, string? filePath, string text, Encoding encoding)
    {
        _untitledName = untitledName;
        _filePath = filePath;
        _text = text;
        Encoding = encoding;
    }

    /// <summary>The encoding the document is saved with; kept from the file it was opened from.</summary>
    public Encoding Encoding { get; }

    /// <summary>What kind of document this is.</summary>
    public abstract DocumentKind Kind { get; }

    /// <summary>The file name, or the untitled name while there is no file.</summary>
    public string Name => FilePath is null ? _untitledName : Path.GetFileName(FilePath);

    /// <summary>The tab title: the name, with an asterisk while there are unsaved changes.</summary>
    public string Title => IsDirty ? Name + "*" : Name;

    /// <summary>Records that the text now matches the file at <paramref name="path"/>.</summary>
    /// <param name="path">The file the text was saved to.</param>
    public void MarkSaved(string path)
    {
        FilePath = path;
        IsDirty = false;
    }

    partial void OnTextChanged(string value) => IsDirty = true;

    /// <summary>Creates the document type that suits a file name: XSLT for <c>.xsl</c> and <c>.xslt</c>, XML otherwise.</summary>
    /// <param name="path">The file the text came from.</param>
    /// <param name="text">The text.</param>
    /// <param name="encoding">The file's encoding.</param>
    /// <returns>The new document.</returns>
    public static DocumentViewModel ForFile(string path, string text, Encoding encoding)
    {
        string extension = Path.GetExtension(path);
        bool xslt = extension.Equals(".xsl", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".xslt", StringComparison.OrdinalIgnoreCase);
        return xslt
            ? new XsltDocumentViewModel(string.Empty, path, text, encoding)
            : new XmlDocumentViewModel(string.Empty, path, text, encoding);
    }
}
