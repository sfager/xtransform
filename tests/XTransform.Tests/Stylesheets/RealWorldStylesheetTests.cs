using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace XTransform.Tests.Stylesheets;

/// <summary>
/// Real-world stylesheets (P3-17, P5-09): each directory under <c>Stylesheets/RealWorld</c> that does not start with an
/// underscore holds <c>style.xsl</c>, <c>input.xml</c> and <c>expected.out</c> (rendered by a reference processor, see
/// <c>eng/generate-realworld-expected.ps1</c>). A case compares byte for byte, or, where the specifications leave a
/// difference to the processor, after <see cref="RealWorldNormaliser"/> (README.md lists each case's reason).
/// Explicit until gate G3: run with <c>eng/check-realworld.sh</c>.
/// </summary>
[TestFixture]
[Explicit("Real-world stylesheets are a gate G3 check; run via eng/check-realworld.sh")]
internal sealed class RealWorldStylesheetTests
{
    private static IEnumerable<TestCaseData> Cases()
    {
        yield return Case("docbook-article", "sections_lists_inline_markup_and_xrefs");
        yield return Case("dita-task", "modes_named_templates_and_with_param");
        yield return Case("order-invoice", "keys_params_and_recursive_totals");
        yield return Case("config-sanitizer", "identity_transform_with_overrides");
        yield return Case("catalog-report", "text_output_and_string_functions");
        yield return Case("schematron-include", "dsdl_include_with_document_function");
        yield return Case("schematron-expand", "abstract_patterns_and_parameters");
        yield return Case("schematron-compile", "stylesheet_generating_stylesheet");
        yield return Case("schematron-validate", "generated_validator_with_namespaces");
        yield return Case("docbook-html-article", "docbook_xsl_html_with_external_entities");
        yield return Case("docbook-fo-book", "docbook_xsl_fo_with_key_and_number");
    }

    // Cases that need the stylesheet's external entities (DocBook's entity file).
    private static readonly HashSet<string> s_externalEntities = new HashSet<string>(StringComparer.Ordinal)
    {
        "docbook-html-article",
        "docbook-fo-book",
    };

    // Cases whose output differs from the reference in ways the specifications leave open: the order of attributes, the case
    // of an encoding name, how a character is written as a reference and the values generate-id() returns.
    private static readonly HashSet<string> s_normalised = new HashSet<string>(StringComparer.Ordinal)
    {
        "schematron-include",
        "schematron-expand",
        "schematron-compile",
        "schematron-validate",
        "docbook-html-article",
        "docbook-fo-book",
    };

    // Output of indent="yes": the whitespace between the tags is the serializer's choice.
    private static readonly HashSet<string> s_indented = new HashSet<string>(StringComparer.Ordinal)
    {
        "schematron-compile",
    };

    private static TestCaseData Case(string name, string aspect) =>
        new TestCaseData(name).SetName($"RealWorld_{name}_{aspect}");

    [TestCaseSource(nameof(Cases))]
    public void Transform_RealWorldStylesheet_MatchesReferenceOutput(string name)
    {
        // Arrange
        string dir = Path.Combine(TestContext.CurrentContext.TestDirectory, "Stylesheets", "RealWorld", name);
        byte[] expected = File.ReadAllBytes(Path.Combine(dir, "expected.out"));

        // Act
        byte[] actual = Render(dir);

        // Assert
        if (s_normalised.Contains(name))
        {
            System.Text.Encoding encoding = System.Text.Encoding.GetEncoding(OutputEncoding(expected));
            Assert.That(
                RealWorldNormaliser.Normalise(encoding.GetString(actual), renumberGeneratedIds: true, ignoreIndentation: s_indented.Contains(name)),
                Is.EqualTo(RealWorldNormaliser.Normalise(encoding.GetString(expected), renumberGeneratedIds: true, ignoreIndentation: s_indented.Contains(name))));
        }
        else
        {
            Assert.That(actual, Is.EqualTo(expected), () => "actual output:\n" + System.Text.Encoding.UTF8.GetString(actual));
        }
    }

    /// <summary>Rewrites expected.out in the source tree from this engine. Manual use only.</summary>
    [Test]
    [Category("RegenerateRealWorld")]
    public void Regenerate_ExpectedOutputs_FromThisEngine()
    {
        // Arrange
        string? repoDir = TestContext.CurrentContext.TestDirectory;
        while (repoDir is not null && !Directory.Exists(Path.Combine(repoDir, "tests", "XTransform.Tests", "Stylesheets", "RealWorld")))
        {
            repoDir = Path.GetDirectoryName(repoDir);
        }

        Assert.That(repoDir, Is.Not.Null, "repository root not found");
        string source = Path.Combine(repoDir!, "tests", "XTransform.Tests", "Stylesheets", "RealWorld");

        // Act
        foreach (string dir in Directory.GetDirectories(source))
        {
            if (Path.GetFileName(dir)[0] != '_')
            {
                File.WriteAllBytes(Path.Combine(dir, "expected.out"), Render(dir));
            }
        }

        // Assert
        Assert.Pass("expected.out files rewritten; review the diff before committing.");
    }

    // The encoding the output is written in: the XML declaration of the reference output, or the content-type meta element of
    // HTML, else UTF-8.
    private static string OutputEncoding(byte[] output)
    {
        string head = System.Text.Encoding.ASCII.GetString(output, 0, Math.Min(output.Length, 400));
        System.Text.RegularExpressions.Match declared = System.Text.RegularExpressions.Regex.Match(
            head, @"(?:encoding=""|charset=)([A-Za-z0-9_-]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return declared.Success ? declared.Groups[1].Value : "utf-8";
    }

    private static byte[] Render(string dir)
    {
        string name = Path.GetFileName(dir);
        XsltCompilerOptions options = new XsltCompilerOptions { AllowExternalEntities = s_externalEntities.Contains(name) };
        XsltExecutable exe = new XsltCompiler(options).Compile(new Uri(Path.Combine(dir, "style.xsl")));
        string inputPath = Path.Combine(dir, "input.xml");
        using FileStream input = File.OpenRead(inputPath);
        using MemoryStream output = new MemoryStream();
        XsltTransformer transformer = exe.CreateTransformer();
        transformer.InputBaseUri = new Uri(inputPath);
        transformer.Transform(input, output);
        return output.ToArray();
    }
}
