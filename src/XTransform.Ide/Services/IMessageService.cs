namespace XTransform.Ide.Services;

/// <summary>What the user chose when asked about unsaved changes.</summary>
internal enum SaveChoice
{
    /// <summary>Save the document, then go on.</summary>
    Save,

    /// <summary>Throw the changes away and go on.</summary>
    Discard,

    /// <summary>Stop what was being done.</summary>
    Cancel,
}

/// <summary>Tells the user things and asks them questions.</summary>
internal interface IMessageService
{
    /// <summary>Asks whether to save a document with unsaved changes.</summary>
    /// <param name="documentName">The name shown in the prompt.</param>
    /// <returns>The user's choice.</returns>
    public SaveChoice ConfirmSave(string documentName);

    /// <summary>Shows an error.</summary>
    /// <param name="title">The title.</param>
    /// <param name="message">The message.</param>
    public void ShowError(string title, string message);

    /// <summary>Asks a yes/no question.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="message">The question.</param>
    /// <returns><see langword="true"/> for yes.</returns>
    public bool Confirm(string title, string message);
}
