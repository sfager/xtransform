using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Text;

namespace XTransform.Benchmarks;

/// <summary>
/// The scenarios CI times on every run (P5-08). Each is a small stylesheet run on an empty document. <c>--track</c> prints the
/// median of several runs; <c>--track &lt;baseline.json&gt;</c> also fails when a median is more than <see cref="Factor"/> times
/// the recorded one. The factor is wide because CI machines differ: it catches an algorithm turning quadratic, not a few percent.
/// </summary>
internal static class TrackedScenarios
{
    internal const double Factor = 3.0;

    private const string Head = "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:f='urn:f'>";

    private static readonly (string Name, string Stylesheet)[] s_scenarios =
    {
        // The shape of normalize-unicode-008: a value tested against very large ranges, many times.
        ("range-membership", Head +
            "<xsl:function name='f:valid' as='xs:boolean'><xsl:param name='c' as='xs:integer'/>" +
            "<xsl:sequence select='$c=9 or $c=(32 to 55295) or $c=(57344 to 65533) or $c=(65536 to 1114111)'/></xsl:function>" +
            "<xsl:template match='/'><xsl:value-of select='count(for $i in 1 to 100000 return if (f:valid($i)) then $i else ())'/></xsl:template></xsl:stylesheet>"),

        // A recursive function 5,000 deep (the limit is 10,000): the cost of the call stack and of unwinding it.
        ("deep-recursion", Head +
            "<xsl:function name='f:depth' as='xs:integer'><xsl:param name='n' as='xs:integer'/>" +
            "<xsl:sequence select='if ($n = 0) then 0 else 1 + f:depth($n - 1)'/></xsl:function>" +
            "<xsl:template match='/'><xsl:value-of select='f:depth(5000)'/></xsl:template></xsl:stylesheet>"),

        // xs:decimal addition and division, which are BigInteger-backed since P5-07.
        ("decimal-arithmetic", Head +
            "<xsl:template match='/'><xsl:value-of select='sum(for $i in 1 to 200000 return ($i * 1.25) div 3.5)'/></xsl:template></xsl:stylesheet>"),

        ("million-item-loop", Head +
            "<xsl:template match='/'><xsl:value-of select='count(for $i in 1 to 1000000 return $i * 2)'/></xsl:template></xsl:stylesheet>"),

        ("tokenize-and-regex", Head +
            "<xsl:template match='/'><xsl:variable name='t' select='string-join(for $i in 1 to 50000 return concat(\"k\", $i, \"=\", $i * 3), \";\")'/>" +
            "<xsl:value-of select='count(tokenize($t, \";\")[matches(., \"^k[0-9]+=[0-9]*7$\")])'/></xsl:template></xsl:stylesheet>"),
    };

    internal static int Run(string? baselinePath)
    {
        Dictionary<string, double> baseline = baselinePath is null ? new Dictionary<string, double>() : ReadBaseline(baselinePath);
        StringBuilder json = new StringBuilder("{\n");
        int failures = 0;
        for (int s = 0; s < s_scenarios.Length; s++)
        {
            (string name, string stylesheet) = s_scenarios[s];
            XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));
            double[] ms = new double[5];
            Once(executable); // warm up
            for (int i = 0; i < ms.Length; i++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                Once(executable);
                ms[i] = watch.Elapsed.TotalMilliseconds;
            }

            Array.Sort(ms);
            double median = ms[ms.Length / 2];
            string verdict = string.Empty;
            if (baseline.TryGetValue(name, out double recorded) && median > recorded * Factor)
            {
                verdict = string.Format(CultureInfo.InvariantCulture, "  REGRESSION (baseline {0:F1} ms, limit x{1})", recorded, Factor);
                failures++;
            }

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-22} {1,9:F1} ms{2}", name, median, verdict));
            json.Append(string.Format(CultureInfo.InvariantCulture, "  \"{0}\": {1:F1}{2}\n", name, median, s < s_scenarios.Length - 1 ? "," : string.Empty));
        }

        json.Append("}\n");
        Console.WriteLine();
        Console.WriteLine(json.ToString());
        return failures == 0 ? 0 : 1;
    }

    // A thread with a large stack, as the conformance harness uses: the 5,000-deep recursion needs more than the 1 MB of a
    // Windows main thread.
    private static void Once(XsltExecutable executable)
    {
        Exception? failure = null;
        Thread worker = new Thread(
            () =>
            {
                try
                {
                    using MemoryStream input = new MemoryStream(Encoding.UTF8.GetBytes("<doc/>"));
                    using MemoryStream output = new MemoryStream();
                    executable.CreateTransformer().Transform(input, output);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            },
            256 * 1024 * 1024);
        worker.Start();
        worker.Join();
        if (failure is not null)
        {
            throw new InvalidOperationException("scenario failed: " + failure.Message, failure);
        }
    }

    private static Dictionary<string, double> ReadBaseline(string path)
    {
        // The file is a flat object of name: milliseconds, written by this class; no JSON library is needed.
        Dictionary<string, double> result = new Dictionary<string, double>();
        foreach (string line in File.ReadAllLines(path))
        {
            string[] parts = line.Trim().TrimEnd(',').Split(':');
            if (parts.Length == 2 && parts[0].StartsWith('"')
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                result[parts[0].Trim('"')] = value;
            }
        }

        return result;
    }
}
