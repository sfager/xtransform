using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using XTransform.Ide.Services;

namespace XTransform.Ide.Views;

/// <summary>Draws a red wavy underline under the place each diagnostic points at.</summary>
internal sealed class DiagnosticRenderer : IBackgroundRenderer
{
    private static readonly Pen s_pen = CreatePen(Brushes.Red);
    private static readonly Pen s_warningPen = CreatePen(Brushes.DarkOrange);

    private readonly TextView _textView;
    private IReadOnlyList<DocumentDiagnostic> _diagnostics = System.Array.Empty<DocumentDiagnostic>();

    /// <summary>Creates a renderer for <paramref name="textView"/>.</summary>
    /// <param name="textView">The view to draw in.</param>
    public DiagnosticRenderer(TextView textView)
    {
        _textView = textView;
    }

    /// <inheritdoc />
    public KnownLayer Layer => KnownLayer.Selection;

    /// <summary>Sets what to underline and redraws.</summary>
    /// <param name="diagnostics">The current diagnostics.</param>
    public void SetDiagnostics(IReadOnlyList<DocumentDiagnostic> diagnostics)
    {
        _diagnostics = diagnostics;
        _textView.InvalidateLayer(Layer);
    }

    /// <inheritdoc />
    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        TextDocument? document = textView.Document;
        if (document is null || _diagnostics.Count == 0 || !textView.VisualLinesValid)
        {
            return;
        }

        foreach (DocumentDiagnostic diagnostic in _diagnostics)
        {
            if (diagnostic.Line < 1 || diagnostic.Line > document.LineCount)
            {
                continue;
            }

            DocumentLine line = document.GetLineByNumber(diagnostic.Line);
            int offset = line.Offset + System.Math.Clamp(diagnostic.Column - 1, 0, line.Length);
            TextSegment segment = new TextSegment { StartOffset = offset, Length = UnderlineLength(document, line, offset) };
            foreach (Rect rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                DrawSquiggle(drawingContext, rect, diagnostic.Severity == DiagnosticSeverity.Warning ? s_warningPen : s_pen);
            }
        }
    }

    // Underline the name or token at the error position; at the end of a line, the last character before it.
    private static int UnderlineLength(TextDocument document, DocumentLine line, int offset)
    {
        int end = line.EndOffset;
        if (offset >= end)
        {
            return 0;
        }

        int length = 0;
        while (offset + length < end && length < 24 && IsTokenChar(document.GetCharAt(offset + length)))
        {
            length++;
        }

        return length == 0 ? 1 : length;
    }

    private static bool IsTokenChar(char c) => char.IsLetterOrDigit(c) || c == ':' || c == '_' || c == '-' || c == '.';

    private static void DrawSquiggle(DrawingContext drawingContext, Rect rect, Pen pen)
    {
        const double step = 2.0;
        double y = rect.Bottom - 1;
        StreamGeometry geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            bool up = false;
            context.BeginFigure(new Point(rect.Left, y), isFilled: false, isClosed: false);
            for (double x = rect.Left + step; x <= rect.Right + step; x += step)
            {
                context.LineTo(new Point(x, up ? y : y - step), isStroked: true, isSmoothJoin: false);
                up = !up;
            }
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private static Pen CreatePen(Brush brush)
    {
        Pen pen = new Pen(brush, 1);
        pen.Freeze();
        return pen;
    }
}
