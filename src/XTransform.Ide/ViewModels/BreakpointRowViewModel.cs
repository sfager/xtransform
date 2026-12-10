using CommunityToolkit.Mvvm.ComponentModel;

namespace XTransform.Ide.ViewModels;

/// <summary>One breakpoint in the Debug tab's list: where it is, and its condition, which the user can edit.</summary>
internal sealed partial class BreakpointRowViewModel : ObservableObject
{
    private string _condition;

    /// <summary>Creates a row.</summary>
    /// <param name="document">The stylesheet the breakpoint is in.</param>
    /// <param name="line">The 1-based line.</param>
    public BreakpointRowViewModel(XsltDocumentViewModel document, int line)
    {
        Document = document;
        Line = line;
        _condition = document.ConditionOf(line) ?? string.Empty;
    }

    /// <summary>The stylesheet the breakpoint is in.</summary>
    public XsltDocumentViewModel Document { get; }

    /// <summary>The 1-based line.</summary>
    public int Line { get; }

    /// <summary>The file name of the stylesheet.</summary>
    public string File => Document.Name;

    /// <summary>The XPath expression that must be true for the run to pause here; blank for none.</summary>
    public string Condition
    {
        get => _condition;
        set
        {
            string text = value ?? string.Empty;
            if (SetProperty(ref _condition, text))
            {
                Document.SetCondition(Line, text);
            }
        }
    }

    /// <summary>Takes the condition from the document without writing it back.</summary>
    /// <returns>True when it changed.</returns>
    internal bool Refresh()
    {
        string current = Document.ConditionOf(Line) ?? string.Empty;
        if (string.Equals(current, _condition, System.StringComparison.Ordinal))
        {
            return false;
        }

        _condition = current;
        OnPropertyChanged(nameof(Condition));
        return true;
    }
}

/// <summary>An expression evaluated at every pause.</summary>
internal sealed partial class WatchViewModel : ObservableObject
{
    [ObservableProperty]
    private string _value = Services.DebugEvaluation.NotPaused.Text;

    [ObservableProperty]
    private bool _isError;

    /// <summary>Creates a watch.</summary>
    /// <param name="expression">The XPath expression.</param>
    public WatchViewModel(string expression) => Expression = expression;

    /// <summary>The XPath expression.</summary>
    public string Expression { get; }
}
