using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace XTransform.Ide.Views;

/// <summary>A strip left of the line numbers that shows a red dot on each line with a breakpoint; clicking a line toggles its breakpoint.</summary>
internal sealed class BreakpointMargin : AbstractMargin
{
    private const double MarginWidth = 16;

    private static readonly SolidColorBrush s_dot = CreateBrush(Color.FromRgb(0xC8, 0x32, 0x32));

    private static readonly Pen s_ring = CreatePen(Color.FromRgb(0xC8, 0x32, 0x32));

    private IReadOnlyCollection<int> _lines = Array.Empty<int>();
    private IReadOnlyCollection<int> _conditional = Array.Empty<int>();
    private TextView? _subscribed;

    /// <summary>Raised with the 1-based line the user clicked.</summary>
    public event Action<int>? LineClicked;

    /// <summary>Sets the lines to mark and redraws.</summary>
    /// <param name="lines">The lines with a breakpoint.</param>
    /// <param name="conditional">Those among them that have a condition: drawn as a ring with a dot.</param>
    public void SetLines(IReadOnlyCollection<int> lines, IReadOnlyCollection<int>? conditional = null)
    {
        _lines = lines;
        _conditional = conditional ?? Array.Empty<int>();
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new Size(MarginWidth, 0);

    /// <inheritdoc />
    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (_subscribed is not null)
        {
            _subscribed.VisualLinesChanged -= OnVisualLinesChanged;
        }

        _subscribed = newTextView;
        if (newTextView is not null)
        {
            newTextView.VisualLinesChanged += OnVisualLinesChanged;
        }

        base.OnTextViewChanged(oldTextView, newTextView!);
    }

    private void OnVisualLinesChanged(object? sender, EventArgs e) => InvalidateVisual();

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        TextView? textView = TextView;
        if (textView is null || !textView.VisualLinesValid || _lines.Count == 0)
        {
            return;
        }

        foreach (VisualLine visual in textView.VisualLines)
        {
            int number = visual.FirstDocumentLine.LineNumber;
            if (!ContainsLine(_lines, number))
            {
                continue;
            }

            double top = visual.GetTextLineVisualYPosition(visual.TextLines[0], VisualYPosition.LineTop) - textView.VerticalOffset;
            double height = textView.DefaultLineHeight;
            double diameter = Math.Min(height - 4, MarginWidth - 4);
            Point centre = new Point(MarginWidth / 2, top + height / 2);
            if (ContainsLine(_conditional, number))
            {
                drawingContext.DrawEllipse(null, s_ring, centre, diameter / 2 - 0.5, diameter / 2 - 0.5);
                drawingContext.DrawEllipse(s_dot, null, centre, diameter / 5, diameter / 5);
            }
            else
            {
                drawingContext.DrawEllipse(s_dot, null, centre, diameter / 2, diameter / 2);
            }
        }
    }

    private static bool ContainsLine(IReadOnlyCollection<int> lines, int line)
    {
        foreach (int candidate in lines)
        {
            if (candidate == line)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        TextView? textView = TextView;
        if (textView is null || !textView.VisualLinesValid)
        {
            return;
        }

        VisualLine? visual = textView.GetVisualLineFromVisualTop(e.GetPosition(textView).Y + textView.VerticalOffset);
        if (visual is not null)
        {
            LineClicked?.Invoke(visual.FirstDocumentLine.LineNumber);
            e.Handled = true;
        }
    }

    private static Pen CreatePen(Color color)
    {
        Pen pen = new Pen(CreateBrush(color), 1.5);
        pen.Freeze();
        return pen;
    }

    private static SolidColorBrush CreateBrush(Color color)
    {
        SolidColorBrush brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
