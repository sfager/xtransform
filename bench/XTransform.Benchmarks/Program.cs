using System;
using BenchmarkDotNet.Running;

namespace XTransform.Benchmarks;

internal static class Program
{
    private static void Main(string[] args)
    {
        // "--measure-load <file>" loads one document and prints the time and memory once, without BenchmarkDotNet's repetitions
        // (for the 54 MB acceptance check of P4-27).
        if (args.Length == 2 && args[0] == "--measure-load")
        {
            LargeInputMeasure.MeasureLoad(args[1]);
            return;
        }

        if (args.Length >= 1 && args[0] == "--track")
        {
            Environment.Exit(TrackedScenarios.Run(args.Length > 1 ? args[1] : null));
        }

        if (args.Length == 4 && args[0] == "--measure-xslt")
        {
            XsltMeasure.Run(args[1], args[2], args[3]);
            return;
        }

        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
