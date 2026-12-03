using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;

namespace XTransform.Conformance;

/// <summary>
/// Represents a resolved QT3 test environment: source documents, namespace bindings, and param values.
/// </summary>
internal sealed class Qt3Environment
{
    private static readonly XNamespace Ns = "http://www.w3.org/2010/09/qt-fots-catalog";

    /// <summary>Environment name (from the catalog), or empty for inline environments.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Path to the source document with role=".", or null.</summary>
    public string? ContextSourceFile { get; init; }

    /// <summary>The static base URI of the environment (<c>static-base-uri</c>), or null.</summary>
    public string? StaticBaseUri { get; init; }

    /// <summary>Source files by their role (not including the "." context role).</summary>
    public Dictionary<string, string> SourceByRole { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Namespace prefix → URI bindings declared in the environment.</summary>
    public Dictionary<string, string> Namespaces { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Variable parameter name → select-expression bindings.</summary>
    public Dictionary<string, string> Params { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The URI a source document is available at (<c>fn:doc</c>) → its file; a source with a role may have one too.</summary>
    public Dictionary<string, string> DocumentsByUri { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The collections by URI (an empty URI is the default collection) → the files of their documents.</summary>
    public Dictionary<string, List<string>> CollectionFiles { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);

    /// <summary>Parses an &lt;environment&gt; element relative to <paramref name="baseDir"/>.</summary>
    public static Qt3Environment FromXml(XElement envElement, string? baseDir)
    {
        string envName = (string?)envElement.Attribute("name") ?? string.Empty;
        string? contextSourceFile = null;
        string? staticBaseUri = null;
        Dictionary<string, string> sourceByRole = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, string> namespaces = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, string> paramss = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, string> documentsByUri = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, List<string>> collectionFiles = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (XElement child in envElement.Elements())
        {
            string local = child.Name.LocalName;

            if (local == "collection")
            {
                // <collection uri="..."><source file="..."/>...</collection>; a collection made by a query has no files and is left out
                string? collectionUri = (string?)child.Attribute("uri");
                List<string> files = new List<string>();
                foreach (XElement member in child.Elements())
                {
                    string? memberFile = member.Name.LocalName == "source" ? (string?)member.Attribute("file") : null;
                    if (memberFile is not null)
                    {
                        files.Add(baseDir is not null ? Path.GetFullPath(Path.Combine(baseDir, memberFile)) : memberFile);
                    }
                }

                if (collectionUri is not null && files.Count > 0)
                {
                    collectionFiles[collectionUri] = files;
                }
            }
            else if (local == "source")
            {
                string? role = (string?)child.Attribute("role");
                string? file = (string?)child.Attribute("file");
                string? sourceUri = (string?)child.Attribute("uri");
                if (file is null)
                {
                    continue;
                }

                // Resolve relative to baseDir
                string resolved = baseDir is not null
                    ? Path.GetFullPath(Path.Combine(baseDir, file))
                    : file;

                if (sourceUri is not null)
                {
                    documentsByUri[sourceUri] = resolved;
                }

                if (role is null)
                {
                    continue;
                }

                if (role == ".")
                {
                    contextSourceFile = resolved;
                }
                else
                {
                    sourceByRole[role] = resolved;
                }
            }
            else if (local == "static-base-uri")
            {
                staticBaseUri = (string?)child.Attribute("uri");
            }
            else if (local == "namespace")
            {
                string? prefix = (string?)child.Attribute("prefix");
                string? uri = (string?)child.Attribute("uri");
                if (prefix is not null && uri is not null)
                {
                    namespaces[prefix] = uri;
                }
            }
            else if (local == "param")
            {
                string? name = (string?)child.Attribute("name");
                string? select = (string?)child.Attribute("select");
                if (name is not null && select is not null)
                {
                    paramss[name] = select;
                }
            }
            // schema, description, created, etc. are ignored
        }

        Qt3Environment env = new Qt3Environment
        {
            Name = envName,
            ContextSourceFile = contextSourceFile,
            StaticBaseUri = staticBaseUri,
        };

        foreach (KeyValuePair<string, string> kv in sourceByRole)
        {
            env.SourceByRole[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in namespaces)
        {
            env.Namespaces[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in paramss)
        {
            env.Params[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in documentsByUri)
        {
            env.DocumentsByUri[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, List<string>> kv in collectionFiles)
        {
            env.CollectionFiles[kv.Key] = kv.Value;
        }

        return env;
    }

    /// <summary>
    /// Merges set-level and test-case-level environments. Test-case values override set-level values.
    /// Either argument may be null.
    /// </summary>
    public static Qt3Environment Merge(Qt3Environment? setLevel, Qt3Environment? caseLevel)
    {
        if (setLevel is null && caseLevel is null)
        {
            return new Qt3Environment();
        }

        if (setLevel is null)
        {
            return caseLevel!;
        }

        if (caseLevel is null)
        {
            return setLevel;
        }

        Qt3Environment merged = new Qt3Environment
        {
            Name = caseLevel.Name.Length > 0 ? caseLevel.Name : setLevel.Name,
            ContextSourceFile = caseLevel.ContextSourceFile ?? setLevel.ContextSourceFile,
            StaticBaseUri = caseLevel.StaticBaseUri ?? setLevel.StaticBaseUri,
        };

        foreach (KeyValuePair<string, string> kv in setLevel.SourceByRole)
        {
            merged.SourceByRole[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in caseLevel.SourceByRole)
        {
            merged.SourceByRole[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in setLevel.Namespaces)
        {
            merged.Namespaces[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in caseLevel.Namespaces)
        {
            merged.Namespaces[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in setLevel.Params)
        {
            merged.Params[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in caseLevel.Params)
        {
            merged.Params[kv.Key] = kv.Value;
        }

        foreach (Qt3Environment level in new[] { setLevel, caseLevel })
        {
            foreach (KeyValuePair<string, string> kv in level.DocumentsByUri)
            {
                merged.DocumentsByUri[kv.Key] = kv.Value;
            }

            foreach (KeyValuePair<string, List<string>> kv in level.CollectionFiles)
            {
                merged.CollectionFiles[kv.Key] = kv.Value;
            }
        }

        return merged;
    }
}
