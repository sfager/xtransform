using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Rendering;

namespace XTransform.Ide.Views;

/// <summary>Colours the line the debugger is paused at.</summary>
internal sealed class DebugLineRenderer : IBackgroundRenderer
{
    private static readonly SolidColorBrush s_brush = CreateBrush();

    private readonly TextView _textView;
    private int? _line;

    /// <summary>Creates a renderer for <paramref name="textView"/>.</summary>
    /// <param name="textView">The view to draw in.</param>
    public DebugLineRenderer(TextView textView)
    {
        _textView = textView;
    }

    /// <inheritdoc />
    public KnownLayer Layer => KnownLayer.Background;

    /// <summary>Sets the line to colour and redraws.</summary>
    /// <param name="line">The 1-based line, or <see langword="null"/> for none.</param>
    public void SetLine(int? line)
    {
        _line = line;
        _textView.InvalidateLayer(Layer);
    }

    /// <inheritdoc />
    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_line is not { } line || !textView.VisualLinesValid)
        {
            return;
        }

        foreach (VisualLine visual in textView.VisualLines)
        {
            if (visual.FirstDocumentLine.LineNumber != line)
            {
                continue;
            }

            double top = visual.GetTextLineVisualYPosition(visual.TextLines[0], VisualYPosition.LineTop) - textView.VerticalOffset;
            drawingContext.DrawRectangle(s_brush, null, new Rect(0, top, textView.ActualWidth, textView.DefaultLineHeight));
        }
    }

    private static SolidColorBrush CreateBrush()
    {
        SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(0x90, 0xFF, 0xE0, 0x4A));
        brush.Freeze();
        return brush;
    }
}
