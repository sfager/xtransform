using System;
using System.IO;
using System.Text;
using BenchmarkDotNet.Attributes;
using XTransform.Xdm;

namespace XTransform.Benchmarks;

/// <summary>Large inputs (P4-27): loading a document of about 50 MB, a million-item loop and a million-item sort.</summary>
[MemoryDiagnoser]
public class LargeInputBenchmarks
{
    private const string Loop =
        "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
        "<xsl:template match='/'><xsl:value-of select='count(for $i in 1 to 1000000 return $i * 2)'/></xsl:template></xsl:stylesheet>";

    private const string Sort =
        "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
        "<xsl:template match='/'><xsl:variable name='v' select='for $i in 1 to 1000000 return (($i * 7919) mod 1000003)'/>" +
        "<xsl:value-of select='count($v)'/>" +
        "<xsl:for-each select='$v'><xsl:sort select='.' data-type='number'/><xsl:if test='position() = 1'><xsl:value-of select='.'/></xsl:if></xsl:for-each>" +
        "</xsl:template></xsl:stylesheet>";

    private byte[] _document = Array.Empty<byte>();
    private XsltExecutable? _loop;
    private XsltExecutable? _sort;

    [GlobalSetup]
    public void Setup()
    {
        // About 52 MB and a million and a half nodes, shaped like the Unicode character lists of the unicode-90 test set.
        StringBuilder sb = new StringBuilder(55_000_000);
        sb.Append("<?xml version=\"1.0\"?><characters>");
        for (int i = 0; i < 480_000; i++)
        {
            sb.Append("<c cp=\"").Append(i.ToString("X4", System.Globalization.CultureInfo.InvariantCulture)).Append("\" d=\"").Append(i).Append("\" v=\"9.0\" cat=\"Cn\" c=\"&#x").Append((i % 0xD000 + 0x20).ToString("X", System.Globalization.CultureInfo.InvariantCulture)).Append(";\"/>\n");
        }

        sb.Append("</characters>");
        _document = Encoding.UTF8.GetBytes(sb.ToString());
        _loop = new XsltCompiler().Compile(new StringReader(Loop));
        _sort = new XsltCompiler().Compile(new StringReader(Sort));
    }

    /// <summary>Loads the document into a tree.</summary>
    [Benchmark]
    public int LoadLargeDocument()
    {
        using MemoryStream stream = new MemoryStream(_document, writable: false);
        using System.Xml.XmlReader reader = System.Xml.XmlReader.Create(stream, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore });
        return TinyTreeBuilder.Load(reader, new NamePool()).NodeCount;
    }

    /// <summary>A <c>for</c> expression over a million integers.</summary>
    [Benchmark]
    public string MillionItemLoop() => Run(_loop!);

    /// <summary>An <c>xsl:sort</c> of a million numbers.</summary>
    [Benchmark]
    public string MillionItemSort() => Run(_sort!);

    private static string Run(XsltExecutable executable)
    {
        using MemoryStream input = new MemoryStream(Encoding.UTF8.GetBytes("<doc/>"));
        using MemoryStream output = new MemoryStream();
        executable.CreateTransformer().Transform(input, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }
}
