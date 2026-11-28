// Text that must reach the output exactly as it is: the replacement of a character map (Serialization 2.0 §10) and the text of an
// instruction with disable-output-escaping (XSLT 2.0 §20.2). The emitters escape what they are given, so such text travels through
// them as a raw span, which a writer between the emitter and the output decodes. A span is the noncharacter U+FDD2, the UTF-16 code
// units of the text as four hexadecimal digits each (which nothing escapes), and the noncharacter U+FDD3.

using System;
using System.IO;
using System.Text;

namespace XTransform.Serialization;

/// <summary>Encodes raw text for the emitters; <see cref="RawSpanWriter"/> decodes it.</summary>
internal static class RawSpan
{
    /// <summary>Starts a raw span.</summary>
    public const char Start = '﷒';

    /// <summary>Ends a raw span.</summary>
    public const char End = '﷓';

    /// <summary>Returns <paramref name="raw"/> as a span: written as it is, without escaping, when it reaches the output.</summary>
    public static string Encode(string raw)
    {
        StringBuilder sb = new StringBuilder(raw.Length * 4 + 2);
        sb.Append(Start);
        AppendBody(sb, raw);
        return sb.Append(End).ToString();
    }

    /// <summary>Appends the hexadecimal body of a span (without its markers).</summary>
    public static void AppendBody(StringBuilder sb, string raw)
    {
        foreach (char c in raw)
        {
            int v = c;
            sb.Append(Hex(v >> 12)).Append(Hex((v >> 8) & 0xF)).Append(Hex((v >> 4) & 0xF)).Append(Hex(v & 0xF));
        }
    }

    private static char Hex(int digit) => (char)(digit < 10 ? '0' + digit : 'A' + digit - 10);
}

/// <summary>A writer that passes its text on, and writes each raw span it meets as the text the span encodes.</summary>
internal sealed class RawSpanWriter : TextWriter
{
    private readonly TextWriter _inner;
    private readonly bool _ownsInner;
    private readonly StringBuilder _decoded = new StringBuilder();
    private bool _inSpan;
    private int _unit;
    private int _digits;

    /// <summary>Initializes a writer over <paramref name="inner"/>, which it disposes when <paramref name="ownsInner"/> is true.</summary>
    public RawSpanWriter(TextWriter inner, bool ownsInner)
    {
        _inner = inner;
        _ownsInner = ownsInner;
    }

    /// <inheritdoc/>
    public override Encoding Encoding => _inner.Encoding;

    /// <inheritdoc/>
    public override void Write(char value)
    {
        if (!_inSpan)
        {
            if (value == RawSpan.Start)
            {
                _inSpan = true;
                _unit = 0;
                _digits = 0;
                return;
            }

            _inner.Write(value);
            return;
        }

        if (value == RawSpan.End)
        {
            _inSpan = false;
            _inner.Write(_decoded.ToString());
            _decoded.Clear();
            return;
        }

        _unit = (_unit << 4) | HexValue(value);
        if (++_digits == 4)
        {
            _decoded.Append((char)_unit);
            _unit = 0;
            _digits = 0;
        }
    }

    /// <inheritdoc/>
    public override void Write(char[] buffer, int index, int count)
    {
        int run = index;
        int end = index + count;
        for (int i = index; i < end; i++)
        {
            if (_inSpan || buffer[i] == RawSpan.Start)
            {
                if (i > run)
                {
                    _inner.Write(buffer, run, i - run);
                }

                Write(buffer[i]);
                run = i + 1;
            }
        }

        if (end > run)
        {
            _inner.Write(buffer, run, end - run);
        }
    }

    /// <inheritdoc/>
    public override void Write(string? value)
    {
        if (value is null)
        {
            return;
        }

        Write(value.ToCharArray(), 0, value.Length);
    }

    /// <inheritdoc/>
    public override void Flush() => _inner.Flush();

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Flush();
            if (_ownsInner)
            {
                _inner.Dispose();
            }
        }

        base.Dispose(disposing);
    }

    private static int HexValue(char c) => c <= '9' ? c - '0' : (c & 0xDF) - 'A' + 10;
}
