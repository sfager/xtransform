using System.Windows;

namespace XTransform.Ide.Services;

/// <summary>Message boxes.</summary>
internal sealed class WpfMessageService : IMessageService
{
    /// <inheritdoc />
    public SaveChoice ConfirmSave(string documentName)
    {
        MessageBoxResult result = MessageBox.Show(
            "Save changes to " + documentName + "?",
            "XTransform IDE",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);
        return result switch
        {
            MessageBoxResult.Yes => SaveChoice.Save,
            MessageBoxResult.No => SaveChoice.Discard,
            _ => SaveChoice.Cancel,
        };
    }

    /// <inheritdoc />
    public bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void ShowError(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
}
