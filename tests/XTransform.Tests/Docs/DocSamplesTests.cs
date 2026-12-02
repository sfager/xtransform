using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace XTransform.Tests.Docs;

/// <summary>P5-12: every C# sample in the documents is compiled (it is <see cref="DocSamples"/>), run, and quoted unchanged.</summary>
[TestFixture]
internal sealed class DocSamplesTests
{
    private static readonly string[] s_documents = { "README.md", "docs/user-guide.md", "docs/migration-guide.md" };

    private static readonly Regex s_marker = new Regex(@"^<!-- sample: ([a-z0-9-]+) -->\s*$", RegexOptions.Compiled);

    // ── The samples run ─────────────────────────────────────────────────────

    [Test]
    [NonParallelizable]
    public void Quickstart_TransformsFilesInTheCurrentDirectory()
    {
        // Arrange
        string directory = Path.Combine(Path.GetTempPath(), "xtransform-doc-" + Path.GetRandomFileName());
        Directory.CreateDirectory(directory);
        string previous = Directory.GetCurrentDirectory();
        File.WriteAllText(
            Path.Combine(directory, "style.xsl"),
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output omit-xml-declaration='yes'/><xsl:template match='/'><n><xsl:value-of select='count(//i)'/></n></xsl:template></xsl:stylesheet>");
        File.WriteAllText(Path.Combine(directory, "in.xml"), "<r><i/><i/></r>");

        try
        {
            Directory.SetCurrentDirectory(directory);

            // Act
            DocSamples.Quickstart();

            // Assert
            Assert.That(File.ReadAllText(Path.Combine(directory, "out.xml")), Is.EqualTo("<n>2</n>"));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void TransformStrings_WritesTheList() =>
        Assert.That(DocSamples.TransformStrings(), Is.EqualTo("<ul><li>a</li><li>b</li></ul>"));

    [Test]
    public void Parameters_AreUsedByTheStylesheet() =>
        Assert.That(DocSamples.Parameters(), Is.EqualTo("welcome 42"));

    [Test]
    public void InitialTemplate_StartsFromTheNamedTemplate() =>
        Assert.That(DocSamples.InitialTemplate(), Is.EqualTo("started"));

    [Test]
    public void InitialMode_AppliesTemplatesInThatMode() =>
        Assert.That(DocSamples.InitialMode(), Is.EqualTo("short"));

    [Test]
    public void ExtensionFunction_IsCalledFromXPath() =>
        Assert.That(DocSamples.ExtensionFunction(), Is.EqualTo("42"));

    [Test]
    public void OutputSettings_ReportTheXslOutputDeclaration() =>
        Assert.That(DocSamples.OutputSettings(), Is.EqualTo("html iso-8859-1"));

    [Test]
    public void OutputToStream_AppliesTheOutputEncoding() =>
        Assert.That(DocSamples.OutputToStream(), Is.EqualTo(new byte[] { 0x63, 0x61, 0x66, 0xE9 }));

    [Test]
    public void ResultSequence_ReturnsTheItems() =>
        Assert.That(DocSamples.ResultSequence(), Is.EqualTo("total 3"));

    [Test]
    public void ResultDocumentsAndMessages_ReachTheirHandlers()
    {
        // Act
        string second = DocSamples.ResultDocumentsAndMessages(out string message);

        // Assert
        Assert.That(second, Does.Contain("<second"));
        Assert.That(message, Is.EqualTo("writing a second document"));
    }

    [Test]
    public void StaticErrors_ListTheCodeAndTheLine() =>
        Assert.That(DocSamples.StaticErrors(), Has.Count.EqualTo(1).And.One.StartsWith("XTSE0010 at line "));

    [Test]
    public void DynamicError_CarriesTheSpecCode() =>
        Assert.That(DocSamples.DynamicError(), Is.EqualTo("FORG0001"));

    [Test]
    public void Warnings_AreListedOnTheCompiler() =>
        Assert.That(DocSamples.Warnings(), Is.EqualTo("XTRE0270"));

    [Test]
    public void ResourceResolver_ServesTheIncludedModule() =>
        Assert.That(DocSamples.ResourceResolver(), Is.EqualTo("included"));

    [Test]
    public void Compat_RunsAnXslt10StylesheetThroughTheDropIn() =>
        Assert.That(DocSamples.Compat(), Is.EqualTo("42"));

    // ── The documents quote the samples ─────────────────────────────────────

    [TestCaseSource(nameof(s_documents))]
    public void Document_EveryCSharpBlockIsAMarkedSample_AndMatchesTheCode(string document)
    {
        // Arrange
        string? root = FindRepositoryRoot();
        if (root is null)
        {
            Assert.Ignore("The repository root (XTransform.sln) is not above the test output");
        }

        Dictionary<string, string> samples = ReadSamples(File.ReadAllLines(Path.Combine(root!, "tests", "XTransform.Tests", "Docs", "DocSamples.cs")));
        string[] lines = File.ReadAllLines(Path.Combine(root!, document));
        List<string> problems = new List<string>();

        // Act
        for (int i = 0; i < lines.Length; i++)
        {
            Match marker = s_marker.Match(lines[i]);
            bool fence = lines[i].StartsWith("```csharp", StringComparison.Ordinal);
            if (fence && (i == 0 || !s_marker.IsMatch(lines[i - 1])))
            {
                problems.Add(document + ":" + (i + 1) + " a csharp block has no <!-- sample: name --> line before it");
            }

            if (!marker.Success)
            {
                continue;
            }

            string name = marker.Groups[1].Value;
            if (i + 1 >= lines.Length || !lines[i + 1].StartsWith("```csharp", StringComparison.Ordinal))
            {
                problems.Add(document + ":" + (i + 1) + " sample '" + name + "' is not followed by a csharp block");
                continue;
            }

            StringBuilder shown = new StringBuilder();
            int end = i + 2;
            while (end < lines.Length && !lines[end].StartsWith("```", StringComparison.Ordinal))
            {
                shown.Append(lines[end].TrimEnd()).Append('\n');
                end++;
            }

            if (!samples.TryGetValue(name, out string? code))
            {
                problems.Add(document + ":" + (i + 1) + " there is no sample named '" + name + "' in DocSamples.cs");
            }
            else if (!string.Equals(shown.ToString(), code, StringComparison.Ordinal))
            {
                problems.Add(document + ":" + (i + 1) + " the block for '" + name + "' differs from DocSamples.cs");
            }
        }

        // Assert
        Assert.That(problems, Is.Empty);
    }

    [Test]
    public void Documents_ShowEverySample()
    {
        // Arrange
        string? root = FindRepositoryRoot();
        if (root is null)
        {
            Assert.Ignore("The repository root (XTransform.sln) is not above the test output");
        }

        Dictionary<string, string> samples = ReadSamples(File.ReadAllLines(Path.Combine(root!, "tests", "XTransform.Tests", "Docs", "DocSamples.cs")));
        HashSet<string> shown = new HashSet<string>(StringComparer.Ordinal);
        foreach (string document in s_documents)
        {
            foreach (string line in File.ReadAllLines(Path.Combine(root!, document)))
            {
                Match marker = s_marker.Match(line);
                if (marker.Success)
                {
                    shown.Add(marker.Groups[1].Value);
                }
            }
        }

        // Act
        List<string> unused = new List<string>();
        foreach (string name in samples.Keys)
        {
            if (!shown.Contains(name))
            {
                unused.Add(name);
            }
        }

        // Assert
        Assert.That(unused, Is.Empty, "samples that no document shows");
    }

    // The lines between "// <sample name>" and "// </sample>", with the indentation of the first line removed.
    private static Dictionary<string, string> ReadSamples(string[] lines)
    {
        Regex start = new Regex(@"^(\s*)// <sample name=""([a-z0-9-]+)"">\s*$");
        Dictionary<string, string> samples = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < lines.Length; i++)
        {
            Match match = start.Match(lines[i]);
            if (!match.Success)
            {
                continue;
            }

            string indent = match.Groups[1].Value;
            StringBuilder code = new StringBuilder();
            i++;
            while (i < lines.Length && lines[i].Trim() != "// </sample>")
            {
                string line = lines[i].TrimEnd();
                code.Append(line.StartsWith(indent, StringComparison.Ordinal) ? line.Substring(indent.Length) : line).Append('\n');
                i++;
            }

            samples.Add(match.Groups[2].Value, code.ToString());
        }

        return samples;
    }

    private static string? FindRepositoryRoot()
    {
        DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "XTransform.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName;
    }
}
