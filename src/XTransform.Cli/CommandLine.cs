using System;
using System.Collections.Generic;
using XTransform.Xdm;

namespace XTransform.Cli;

/// <summary>The parsed command line of <c>xtransform</c>.</summary>
internal sealed class CommandLine
{
    /// <summary>Shown for <c>-?</c>, <c>-h</c> and <c>--help</c>.</summary>
    public bool Help { get; private set; }

    /// <summary>Shown for <c>--version</c>.</summary>
    public bool Version { get; private set; }

    /// <summary><c>-s:</c>; <c>-</c> is standard input.</summary>
    public string? Source { get; private set; }

    /// <summary><c>-xsl:</c>.</summary>
    public string? Stylesheet { get; private set; }

    /// <summary><c>-o:</c>; standard output when <see langword="null"/>.</summary>
    public string? Output { get; private set; }

    /// <summary><c>-it:</c>.</summary>
    public QName? InitialTemplate { get; private set; }

    /// <summary><c>-im:</c>.</summary>
    public QName? InitialMode { get; private set; }

    /// <summary><c>-ee</c>: read the external entities of the stylesheet.</summary>
    public bool AllowExternalEntities { get; private set; }

    /// <summary><c>-wx</c>: a compile-time warning fails the compilation.</summary>
    public bool WarningsAsErrors { get; private set; }

    /// <summary><c>-quiet</c>: no warnings on standard error.</summary>
    public bool Quiet { get; private set; }

    /// <summary>The <c>name=value</c> arguments, in order.</summary>
    public List<KeyValuePair<QName, string>> Parameters { get; } = new List<KeyValuePair<QName, string>>();

    /// <summary>Parses <paramref name="args"/>; throws <see cref="UsageException"/> for anything that is not valid.</summary>
    public static CommandLine Parse(string[] args)
    {
        CommandLine result = new CommandLine();
        foreach (string arg in args)
        {
            result.Apply(arg);
        }

        if (result.Help || result.Version)
        {
            return result;
        }

        if (result.Stylesheet is null)
        {
            throw new UsageException("The stylesheet is missing: give -xsl:<file>");
        }

        if (result.Source is null && result.InitialTemplate is null)
        {
            throw new UsageException("There is nothing to transform: give -s:<file> or -it:<name>");
        }

        return result;
    }

    private void Apply(string arg)
    {
        switch (arg)
        {
            case "-?":
            case "-h":
            case "--help":
                Help = true;
                return;
            case "--version":
                Version = true;
                return;
            case "-ee":
                AllowExternalEntities = true;
                return;
            case "-wx":
                WarningsAsErrors = true;
                return;
            case "-quiet":
                Quiet = true;
                return;
        }

        if (TryOption(arg, "-s:", out string? value))
        {
            Source = Single(Source, arg, value);
        }
        else if (TryOption(arg, "-xsl:", out value))
        {
            Stylesheet = Single(Stylesheet, arg, value);
        }
        else if (TryOption(arg, "-o:", out value))
        {
            Output = Single(Output, arg, value);
        }
        else if (TryOption(arg, "-it:", out value))
        {
            InitialTemplate = ParseName(arg, value, InitialTemplate is null);
        }
        else if (TryOption(arg, "-im:", out value))
        {
            InitialMode = ParseName(arg, value, InitialMode is null);
        }
        else if (arg.Length > 0 && arg[0] == '-')
        {
            throw new UsageException("Unknown option '" + arg + "'");
        }
        else
        {
            AddParameter(arg);
        }
    }

    private static bool TryOption(string arg, string prefix, out string? value)
    {
        if (arg.StartsWith(prefix, StringComparison.Ordinal))
        {
            value = arg.Substring(prefix.Length);
            return true;
        }

        value = null;
        return false;
    }

    // "-xsl:a.xsl" gives "-xsl:".
    private static string OptionName(string arg)
    {
        int colon = arg.IndexOf(':');
        return arg.Substring(0, colon + 1);
    }

    private static string Single(string? current, string arg, string? value)
    {
        if (current is not null)
        {
            throw new UsageException("The option '" + OptionName(arg) + "' is given more than once");
        }

        if (string.IsNullOrEmpty(value))
        {
            throw new UsageException("The option '" + arg + "' needs a value");
        }

        return value!;
    }

    // A name is a local name or Clark notation, {uri}local; there are no prefixes on a command line.
    private static QName ParseName(string arg, string? value, bool first)
    {
        if (!first)
        {
            throw new UsageException("The option '" + OptionName(arg) + "' is given more than once");
        }

        if (string.IsNullOrEmpty(value))
        {
            throw new UsageException("The option '" + arg + "' needs a name");
        }

        return ParseQName(value!, "The name '" + value + "' in '" + arg + "'");
    }

    private void AddParameter(string arg)
    {
        int equals = arg.IndexOf('=');
        if (equals <= 0)
        {
            throw new UsageException("Unexpected argument '" + arg + "': a stylesheet parameter is written name=value");
        }

        QName name = ParseQName(arg.Substring(0, equals), "The parameter name in '" + arg + "'");
        Parameters.Add(new KeyValuePair<QName, string>(name, arg.Substring(equals + 1)));
    }

    private static QName ParseQName(string text, string what)
    {
        try
        {
            QName name = QName.ParseClark(text);
            if (name.LocalName.Length == 0 || name.LocalName.AsSpan().IndexOfAny(':', '{', '}') >= 0)
            {
                throw new UsageException(what + " is not a valid name; write a local name or {uri}local");
            }

            return name;
        }
        catch (ArgumentException)
        {
            throw new UsageException(what + " is not a valid name; write a local name or {uri}local");
        }
    }

}

/// <summary>The command line is wrong; the process exits with <see cref="ExitCodes.Usage"/>.</summary>
internal sealed class UsageException : Exception
{
    public UsageException(string message)
        : base(message)
    {
    }
}
