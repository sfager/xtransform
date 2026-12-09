namespace XTransform.Ide.Services;

/// <summary>Asks the user to choose a file.</summary>
internal interface IFileDialogService
{
    /// <summary>Shows an Open dialog.</summary>
    /// <returns>The chosen path, or <see langword="null"/> when the user cancelled.</returns>
    public string? PickOpenFile();

    /// <summary>Shows an Open dialog for XML Schema files.</summary>
    /// <returns>The chosen path, or <see langword="null"/> when the user cancelled.</returns>
    public string? PickSchemaFile();

    /// <summary>Shows a Save As dialog.</summary>
    /// <param name="suggestedName">The file name to offer.</param>
    /// <returns>The chosen path, or <see langword="null"/> when the user cancelled.</returns>
    public string? PickSaveFile(string suggestedName);
}
