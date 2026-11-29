using System;
using System.Diagnostics;
using System.IO;
using XTransform.Xdm;

namespace XTransform.Benchmarks;

/// <summary>One-shot measurement of loading a large document.</summary>
internal static class LargeInputMeasure
{
    public static void MeasureLoad(string path)
    {
        GC.Collect();
        long before = GC.GetTotalMemory(true);
        Stopwatch watch = Stopwatch.StartNew();
        NamePool pool = new NamePool();
        TinyTree tree;
        using (FileStream stream = File.OpenRead(path))
        using (System.Xml.XmlReader reader = System.Xml.XmlReader.Create(stream, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore }))
        {
            tree = TinyTreeBuilder.Load(reader, pool);
        }

        watch.Stop();
        long peak = Process.GetCurrentProcess().PeakWorkingSet64;
        GC.Collect();
        long retained = GC.GetTotalMemory(true) - before;
        Console.WriteLine($"load {watch.Elapsed.TotalSeconds:F2} s, peak working set {peak / 1048576} MB, retained {retained / 1048576} MB, nodes {tree.NodeCount}");
        GC.KeepAlive(tree);
    }
}

/// <summary>One-shot timing of a transformation.</summary>
internal static class XsltMeasure
{
    public static void Run(string stylesheet, string input, string mode)
    {
        XTransform.XsltExecutable exe = new XTransform.XsltCompiler().Compile(new Uri(Path.GetFullPath(stylesheet)));
        XTransform.XsltTransformer transformer = exe.CreateTransformer();
        if (mode.Length > 0)
        {
            transformer.InitialMode = new XTransform.Xdm.QName(string.Empty, string.Empty, mode);
        }

        Stopwatch watch = Stopwatch.StartNew();
        using FileStream inStream = File.OpenRead(input);
        using MemoryStream output = new MemoryStream();
        transformer.Transform(inStream, output);
        watch.Stop();
        string text = System.Text.Encoding.UTF8.GetString(output.ToArray());
        Console.WriteLine($"{watch.Elapsed.TotalSeconds:F2} s, alloc {GC.GetTotalAllocatedBytes() / 1048576} MB, gen0 {GC.CollectionCount(0)} gen2 {GC.CollectionCount(2)}, peak {Process.GetCurrentProcess().PeakWorkingSet64 / 1048576} MB, output {text.Substring(0, Math.Min(200, text.Length))}");
    }
}
