using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Xml;
using XTransform.Xdm;

namespace XTransform.Cli;

/// <summary>
/// Entry point for the <c>xtransform</c> command-line tool.
/// Argument syntax follows the common XSLT processor convention:
/// <c>xtransform -s:input.xml -xsl:style.xsl -o:output.html [name=value ...]</c>.
/// The principal result is written only when the transformation succeeds, so a failed run never leaves a half-written file.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        using Stream stdin = Console.OpenStandardInput();
        using Stream stdout = Console.OpenStandardOutput();
        return Run(args, stdin, stdout, Console.Error);
    }

    internal static int Run(string[] args, Stream stdin, Stream stdout, TextWriter stderr)
    {
        if (args.Length == 0)
        {
            stderr.WriteLine(UsageText);
            return ExitCodes.Usage;
        }

        CommandLine command;
        try
        {
            command = CommandLine.Parse(args);
        }
        catch (UsageException ex)
        {
            stderr.WriteLine("xtransform: " + ex.Message);
            stderr.WriteLine("Try 'xtransform --help' for the options.");
            return ExitCodes.Usage;
        }

        if (command.Help)
        {
            WriteText(stdout, UsageText);
            return ExitCodes.Success;
        }

        if (command.Version)
        {
            WriteText(stdout, "xtransform " + VersionText);
            return ExitCodes.Success;
        }

        try
        {
            return Transform(command, stdin, stdout, stderr);
        }
        catch (UsageException ex)
        {
            stderr.WriteLine("xtransform: " + ex.Message);
            return ExitCodes.Usage;
        }
        catch (XsltStaticException ex)
        {
            foreach (Diagnostic diagnostic in ex.Errors)
            {
                stderr.WriteLine(Format(diagnostic.Location, diagnostic.Severity == DiagnosticSeverity.Error ? "error" : "warning", diagnostic.Code, diagnostic.Message));
            }

            return ExitCodes.Error;
        }
        catch (XsltDynamicException ex)
        {
            stderr.WriteLine(Format(ex.Location, "error", ex.ErrorCode, ex.Message));
            foreach (SourceSpan frame in ex.TemplateStack)
            {
                stderr.WriteLine("  at " + Where(frame));
            }

            return ExitCodes.Error;
        }
        catch (XTransformException ex)
        {
            stderr.WriteLine(Format(ex.Location, "error", ex.ErrorCode, ex.Message));
            return ExitCodes.Error;
        }
        catch (XmlException ex)
        {
            // A document that is not well-formed XML, whether the stylesheet or the source.
            stderr.WriteLine(Where(new SourceSpan(ex.SourceUri, ex.LineNumber, ex.LinePosition)) + ": error: " + ex.Message);
            return ExitCodes.Error;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine("xtransform: " + ex.Message);
            return ExitCodes.Io;
        }
    }

    private static int Transform(CommandLine command, Stream stdin, Stream stdout, TextWriter stderr)
    {
        string stylesheetPath = Path.GetFullPath(command.Stylesheet!);
        if (!File.Exists(stylesheetPath))
        {
            throw new FileNotFoundException("The stylesheet '" + command.Stylesheet + "' does not exist");
        }

        XsltCompiler compiler = new XsltCompiler(new XsltCompilerOptions
        {
            AllowExternalEntities = command.AllowExternalEntities,
            TreatWarningsAsErrors = command.WarningsAsErrors,
        });
        XsltExecutable executable = compiler.Compile(new Uri(stylesheetPath));
        WriteWarnings(stderr, compiler.Warnings, command.Quiet);

        XsltTransformer transformer = executable.CreateTransformer();
        transformer.InitialTemplate = command.InitialTemplate;
        transformer.InitialMode = command.InitialMode;
        transformer.BaseOutputUri = new Uri(AppendSeparator(command.Output is null
            ? Directory.GetCurrentDirectory()
            : Path.GetDirectoryName(Path.GetFullPath(command.Output))!));
        transformer.ResultDocumentHandler = new FileResultDocumentHandler();
        transformer.MessageListener = message => stderr.WriteLine(message.Text);
        foreach (KeyValuePair<QName, string> parameter in command.Parameters)
        {
            try
            {
                // A command-line value is untyped, so the declared type of the parameter converts it (XSLT 2.0 §9.5).
                transformer.SetParameter(parameter.Key, XdmAtomicValue.UntypedAtomic(parameter.Value));
            }
            catch (ArgumentException)
            {
                throw new UsageException("The stylesheet declares no parameter named '" + parameter.Key.ClarkName + "'");
            }
        }

        using MemoryStream result = new MemoryStream();
        if (command.Source is null)
        {
            transformer.Transform(null, result);
        }
        else if (command.Source == "-")
        {
            transformer.Transform(stdin, result);
        }
        else
        {
            string sourcePath = Path.GetFullPath(command.Source);
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException("The source document '" + command.Source + "' does not exist");
            }

            transformer.InputBaseUri = new Uri(sourcePath);
            using FileStream source = File.OpenRead(sourcePath);
            transformer.Transform(source, result);
        }

        WriteWarnings(stderr, transformer.Warnings, command.Quiet);
        if (command.Output is null)
        {
            result.WriteTo(stdout);
            stdout.Flush();
        }
        else
        {
            File.WriteAllBytes(Path.GetFullPath(command.Output), result.ToArray());
        }

        return ExitCodes.Success;
    }

    private static string AppendSeparator(string directory) =>
        directory.Length > 0 && directory[directory.Length - 1] == Path.DirectorySeparatorChar ? directory : directory + Path.DirectorySeparatorChar;

    private static void WriteWarnings(TextWriter stderr, IReadOnlyList<Diagnostic> warnings, bool quiet)
    {
        if (quiet)
        {
            return;
        }

        foreach (Diagnostic warning in warnings)
        {
            stderr.WriteLine(Format(warning.Location, "warning", warning.Code, warning.Message));
        }
    }

    private static string Format(SourceSpan location, string severity, QName code, string message) =>
        Where(location) + ": " + severity + " " + code.LocalName + ": " + message;

    private static string Where(SourceSpan location)
    {
        if (location.ModuleUri is null || location.Line == 0)
        {
            return "xtransform";
        }

        string module = Uri.TryCreate(location.ModuleUri, UriKind.Absolute, out Uri? uri) && uri.IsFile ? uri.LocalPath : location.ModuleUri;
        return module + "(" + location.Line + "," + location.Column + ")";
    }

    private static void WriteText(Stream stream, string text)
    {
        byte[] bytes = new UTF8Encoding(false).GetBytes(text + Environment.NewLine);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    private static string VersionText
    {
        get
        {
            string? version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            int plus = version?.IndexOf('+') ?? -1;
            return plus >= 0 ? version!.Substring(0, plus) : version ?? "unknown";
        }
    }

    private const string UsageText =
        "Usage: xtransform -xsl:<stylesheet> (-s:<source> | -it:<template>) [options] [name=value ...]\n" +
        "\n" +
        "  -xsl:<file>    Stylesheet\n" +
        "  -s:<file>      Source document; -s:- reads standard input\n" +
        "  -o:<file>      Output file (default: standard output); written only if the run succeeds\n" +
        "  -it:<name>     Initial named template, as a local name or {uri}local\n" +
        "  -im:<name>     Initial mode, as a local name or {uri}local\n" +
        "  name=value     Stylesheet parameter; the value is untyped, so the declared type of the parameter converts it\n" +
        "  -ee            Read the external entities and DTD subset of the stylesheet (off by default)\n" +
        "  -wx            Treat compile-time warnings as errors\n" +
        "  -quiet         Do not write warnings\n" +
        "  -?, -h, --help Show this help\n" +
        "  --version      Show the version\n" +
        "\n" +
        "Exit codes: 0 success; 1 error in the stylesheet, the source or the transformation; 2 wrong command line; 3 file could not be read or written.\n" +
        "Errors, warnings and xsl:message output go to standard error.";
}

/// <summary>The exit codes of the tool.</summary>
internal static class ExitCodes
{
    /// <summary>The run succeeded.</summary>
    public const int Success = 0;

    /// <summary>A static or dynamic error (D3), or a document that is not well-formed.</summary>
    public const int Error = 1;

    /// <summary>The command line is wrong.</summary>
    public const int Usage = 2;

    /// <summary>A file could not be read or written.</summary>
    public const int Io = 3;
}

/// <summary>Writes the secondary result documents of <c>xsl:result-document</c> to files.</summary>
internal sealed class FileResultDocumentHandler : IResultDocumentHandler
{
    public Stream Open(Uri href)
    {
        if (!href.IsFile)
        {
            throw new IOException("A result document needs a file location, not '" + href.AbsoluteUri + "'");
        }

        string? directory = Path.GetDirectoryName(href.LocalPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        return File.Create(href.LocalPath);
    }

    public void Close(Uri href, Stream stream) => stream.Dispose();
}
