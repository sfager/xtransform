using Microsoft.Win32;

namespace XTransform.Ide.Services;

/// <summary>The Windows file dialogs.</summary>
internal sealed class WpfFileDialogService : IFileDialogService
{
    private const string Filter = "XML and XSLT files (*.xml;*.xsl;*.xslt)|*.xml;*.xsl;*.xslt|All files (*.*)|*.*";

    /// <inheritdoc />
    public string? PickOpenFile()
    {
        OpenFileDialog dialog = new OpenFileDialog { Filter = Filter, CheckFileExists = true };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <inheritdoc />
    public string? PickSchemaFile()
    {
        OpenFileDialog dialog = new OpenFileDialog { Filter = "XML Schema files (*.xsd)|*.xsd|All files (*.*)|*.*", CheckFileExists = true, Title = "Choose an XML Schema" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <inheritdoc />
    public string? PickSaveFile(string suggestedName)
    {
        SaveFileDialog dialog = new SaveFileDialog { Filter = Filter, FileName = suggestedName, OverwritePrompt = true };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
