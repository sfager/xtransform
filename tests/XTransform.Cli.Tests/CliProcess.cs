using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace XTransform.Cli.Tests;

/// <summary>The outcome of one run of the <c>xtransform</c> tool.</summary>
internal sealed class CliResult
{
    public CliResult(int exitCode, string stdout, string stderr)
    {
        ExitCode = exitCode;
        Stdout = stdout;
        Stderr = stderr;
    }

    public int ExitCode { get; }

    public string Stdout { get; }

    public string Stderr { get; }
}

/// <summary>Starts the built tool as a process, the way a user's shell does.</summary>
internal static class CliProcess
{
    public static CliResult Run(string workingDirectory, string? stdin, params string[] args)
    {
        ProcessStartInfo start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "XTransform.Cli.dll"));
        foreach (string arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using Process process = Process.Start(start)!;
        process.StandardInput.Write(stdin ?? string.Empty);
        process.StandardInput.Close();

        // Read both streams at once so that neither pipe fills while the other is being read.
        System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(60_000))
        {
            process.Kill();
            throw new TimeoutException("xtransform did not finish within 60 seconds");
        }

        return new CliResult(process.ExitCode, output, error.GetAwaiter().GetResult());
    }
}
