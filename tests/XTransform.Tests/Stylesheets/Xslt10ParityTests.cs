using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace XTransform.Tests.Stylesheets;

/// <summary>
/// XSLT 1.0 parity corpus (decisions.md D6, P4-28). Each directory under
/// <c>Stylesheets/Xslt10Parity</c> holds <c>style.xsl</c>, <c>input.xml</c> and
/// <c>expected.out</c>, the output of the .NET Framework <c>XslCompiledTransform</c>.
/// XTransform must reproduce that output byte for byte, unless the case is listed in
/// <see cref="KnownDifferences"/>: then <c>actual.out</c> holds the output XTransform is expected
/// to produce and <c>docs/compat-differences.md</c> says why it differs.
/// Run with <c>eng/check-parity.sh</c>.
/// </summary>
[TestFixture]
internal sealed class Xslt10ParityTests
{
    // Case directory → the aspect it exercises. The test name is Parity_{case}_{aspect}.
    private static readonly (string Case, string Aspect)[] s_cases =
    {
        ("identity-copy", "identity_transform_of_mixed_content"),
        ("value-of-text", "value_of_and_text_output"),
        ("sort-text-number", "multi_key_sort_with_number_keys"),
        ("sort-case-and-accents", "default_and_upper_first_collation"),
        ("if-choose", "conditionals"),
        ("number-instruction", "xsl_number_formats_and_levels"),
        ("format-number", "format_number_and_decimal_format"),
        ("number-to-string", "number_to_string_conversion"),
        ("key-grouping", "keys_and_distinct_grouping"),
        ("named-template-recursion", "recursive_named_templates_with_params"),
        ("variables-scope", "variable_scope_and_result_tree_fragments"),
        ("attribute-value-templates", "attribute_value_templates"),
        ("element-attribute-sets", "xsl_element_attribute_and_attribute_sets"),
        ("comment-and-pi", "comments_and_processing_instructions"),
        ("strip-preserve-space", "strip_space_and_preserve_space"),
        ("output-html", "html_method_with_doctype"),
        ("output-text-encoding", "text_method_and_character_references"),
        ("output-xml-declaration", "xml_declaration_standalone_and_escaping"),
        ("output-indent", "indent_yes"),
        ("cdata-and-disable-output-escaping", "cdata_section_elements_and_doe"),
        ("namespaces-literal-result", "namespace_nodes_and_literal_result_elements"),
        ("namespace-alias-and-exclude", "namespace_alias_and_exclude_result_prefixes"),
        ("position-last-count", "position_last_count_and_positional_predicates"),
        ("string-functions", "string_functions_with_rounding_edge_cases"),
        ("number-functions", "number_functions_and_mod"),
        ("boolean-number-conversions", "boolean_and_number_conversions"),
        ("comparison-semantics", "comparisons_of_node_sets_and_chains"),
        ("document-function", "document_function_and_stylesheet_document"),
        ("current-and-generate-id", "current_and_generate_id"),
        ("id-function", "id_from_dtd"),
        ("name-functions", "name_local_name_namespace_uri_and_lang"),
        ("message-and-availability", "message_availability_and_system_property"),
        ("import-precedence", "import_precedence_and_apply_imports"),
        ("include-stylesheet", "include_with_variables_and_templates"),
        ("builtin-template-rules", "built_in_template_rules"),
        ("priority-conflicts", "template_priorities_and_conflicts"),
        ("modes-and-union-patterns", "modes_and_union_patterns"),
        ("copy-and-copy-of", "copy_and_copy_of"),
        ("text-whitespace-handling", "whitespace_in_stylesheet_and_text"),
        ("result-tree-fragment", "result_tree_fragment_conversions"),
        ("global-params-defaults", "global_and_template_param_defaults"),
        ("muenchian-grouping-sorted", "muenchian_grouping_with_sort"),
        ("axes-and-predicates", "axes_and_predicates"),
        ("apply-templates-sort-params", "apply_templates_with_sort_and_with_param"),
        ("html-output-detection", "html_output_method_detected_from_root"),
        ("number-string-parsing", "string_to_number_parsing_rules"),
        ("adjacent-atomic-values", "adjacent_atomic_values_in_content"),
        ("format-number-rounding", "format_number_rounding_of_ties"),
        ("system-property-version", "system_property_version_and_vendor"),
        ("double-to-string-form", "double_to_string_form_in_backwards_compatible_mode"),
    };

    /// <summary>
    /// Cases whose output is known to differ from <c>XslCompiledTransform</c>; each is explained in
    /// docs/compat-differences.md. <c>actual.out</c> pins the output XTransform gives.
    /// </summary>
    private static readonly HashSet<string> s_knownDifferences = new HashSet<string>(StringComparer.Ordinal)
    {
        "sort-case-and-accents",
        "number-string-parsing",
        "adjacent-atomic-values",
        "format-number-rounding",
        "system-property-version",
        "double-to-string-form",
        "element-attribute-sets",
        "namespaces-literal-result",
        "namespace-alias-and-exclude",
        "output-html",
        "html-output-detection",
        "output-xml-declaration",
    };

    private static IEnumerable<TestCaseData> Cases()
    {
        foreach ((string name, string aspect) in s_cases)
        {
            yield return new TestCaseData(name).SetName($"Parity_{name}_{aspect}");
        }
    }

    private static IEnumerable<TestCaseData> CompatCases()
    {
        foreach ((string name, string aspect) in s_cases)
        {
            yield return new TestCaseData(name).SetName($"ParityCompat_{name}_{aspect}");
        }
    }

    [TestCaseSource(nameof(Cases))]
    public void Transform_Xslt10Stylesheet_MatchesReferenceOutput(string name) => AssertMatchesReference(name, Render);

    // The same corpus through XTransform.Compat.XslCompiledTransform (P5-03), the way a migrated application calls it.
    [TestCaseSource(nameof(CompatCases))]
    public void Transform_Xslt10StylesheetThroughCompat_MatchesReferenceOutput(string name) => AssertMatchesReference(name, RenderCompat);

    private static void AssertMatchesReference(string name, Func<string, byte[]> render)
    {
        // Arrange
        string dir = CaseDirectory(name);
        bool known = s_knownDifferences.Contains(name);
        string expectedPath = Path.Combine(dir, known ? "actual.out" : "expected.out");
        byte[] expected = File.Exists(expectedPath) ? File.ReadAllBytes(expectedPath) : Array.Empty<byte>();

        // Act
        byte[] actual = render(dir);
        if (!actual.AsSpan().SequenceEqual(expected))
        {
            // Left next to the inputs in the test output directory, for diffing and for pinning a known difference.
            File.WriteAllBytes(Path.Combine(dir, "received.out"), actual);
        }

        // Assert
        Assert.That(actual, Is.EqualTo(expected), () => "actual output:\n" + Encoding.UTF8.GetString(actual));
    }

    [Test]
    public void Corpus_Directories_AllListedAndHaveReferenceOutput()
    {
        // Arrange
        string root = Path.Combine(TestContext.CurrentContext.TestDirectory, "Stylesheets", "Xslt10Parity");
        HashSet<string> listed = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string name, _) in s_cases)
        {
            listed.Add(name);
        }

        // Act
        List<string> unlisted = new List<string>();
        foreach (string dir in Directory.GetDirectories(root))
        {
            string name = Path.GetFileName(dir);
            if (!listed.Contains(name) || !File.Exists(Path.Combine(dir, "expected.out")))
            {
                unlisted.Add(name);
            }
        }

        // Assert
        Assert.That(unlisted, Is.Empty);
        Assert.That(s_cases.Length, Is.GreaterThanOrEqualTo(30));
    }

    /// <summary>
    /// Rewrites expected.out in the source tree with System.Xml.Xsl.XslCompiledTransform. Only the
    /// .NET Framework implementation is the reference, so it runs on net462 under Windows; run it
    /// by hand with <c>dotnet test -f net462 --filter TestCategory=RegenerateParity</c>.
    /// </summary>
    [Test]
    [Category("RegenerateParity")]
    [Explicit("Rewrites the reference outputs in the source tree")]
    public void Regenerate_ExpectedOutputs_FromXslCompiledTransform()
    {
        // Arrange
#if !NETFRAMEWORK
        Assume.That(false, "the reference is the .NET Framework implementation: run with -f net462");
#endif
        string? repoDir = TestContext.CurrentContext.TestDirectory;
        while (repoDir is not null && !Directory.Exists(Path.Combine(repoDir, "tests", "XTransform.Tests", "Stylesheets", "Xslt10Parity")))
        {
            repoDir = Path.GetDirectoryName(repoDir);
        }

        Assert.That(repoDir, Is.Not.Null, "repository root not found");
        string source = Path.Combine(repoDir!, "tests", "XTransform.Tests", "Stylesheets", "Xslt10Parity");

        // Act
        foreach (string dir in Directory.GetDirectories(source))
        {
            File.WriteAllBytes(Path.Combine(dir, "expected.out"), RenderReference(dir));
        }

        // Assert
        Assert.Pass("expected.out files rewritten; review the diff before committing.");
    }

    private static string CaseDirectory(string name) =>
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Stylesheets", "Xslt10Parity", name);

    private static byte[] Render(string dir)
    {
        XsltExecutable exe = new XsltCompiler().Compile(new Uri(Path.Combine(dir, "style.xsl")));
        using FileStream input = File.OpenRead(Path.Combine(dir, "input.xml"));
        using MemoryStream output = new MemoryStream();
        exe.CreateTransformer().Transform(input, output);
        return output.ToArray();
    }

    private static byte[] RenderCompat(string dir)
    {
        XTransform.Compat.XslCompiledTransform xslt = new XTransform.Compat.XslCompiledTransform();
        xslt.Load(Path.Combine(dir, "style.xsl"), new System.Xml.Xsl.XsltSettings(enableDocumentFunction: true, enableScript: false), new System.Xml.XmlUrlResolver());
        System.Xml.XmlReaderSettings readerSettings = new System.Xml.XmlReaderSettings
        {
            DtdProcessing = System.Xml.DtdProcessing.Parse,
            XmlResolver = new System.Xml.XmlUrlResolver(),
        };
        using MemoryStream output = new MemoryStream();
        using System.Xml.XmlReader reader = System.Xml.XmlReader.Create(Path.Combine(dir, "input.xml"), readerSettings);
        using (StreamWriter writer = new StreamWriter(output, new UTF8Encoding(false), 1024, leaveOpen: true))
        {
            // The reference outputs are written without a byte order mark; document() reads local files without a resolver.
            xslt.Transform(reader, null, writer);
        }

        return output.ToArray();
    }

    private static byte[] RenderReference(string dir)
    {
        System.Xml.Xsl.XslCompiledTransform xslt = new System.Xml.Xsl.XslCompiledTransform();
        xslt.Load(Path.Combine(dir, "style.xsl"), new System.Xml.Xsl.XsltSettings(enableDocumentFunction: true, enableScript: false), new System.Xml.XmlUrlResolver());
        System.Xml.XmlWriterSettings settings = xslt.OutputSettings!.Clone();
        settings.Encoding = new UTF8Encoding(false);
        settings.NewLineHandling = System.Xml.NewLineHandling.None;
        settings.NewLineChars = "\n";
        System.Xml.XmlReaderSettings readerSettings = new System.Xml.XmlReaderSettings
        {
            DtdProcessing = System.Xml.DtdProcessing.Parse,
            XmlResolver = new System.Xml.XmlUrlResolver(),
        };
        using MemoryStream output = new MemoryStream();
        using (System.Xml.XmlReader reader = System.Xml.XmlReader.Create(Path.Combine(dir, "input.xml"), readerSettings))
        using (System.Xml.XmlWriter writer = System.Xml.XmlWriter.Create(output, settings))
        {
            xslt.Transform(reader, null, writer);
        }

        return output.ToArray();
    }
}
