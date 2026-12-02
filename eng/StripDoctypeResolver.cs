using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

// Reference-run helper: .NET Framework refuses a document that has a DOCTYPE when the stylesheet loads it with document()
// (DocBook's common/l10n.xml has one), so the reference run reads such files with the DOCTYPE removed. The files on disk
// are not changed.
public class StripDoctypeResolver : XmlUrlResolver
{
    public override object GetEntity(Uri absoluteUri, string role, Type ofObjectToReturn)
    {
        if (absoluteUri.IsFile && absoluteUri.LocalPath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
        {
            string text = File.ReadAllText(absoluteUri.LocalPath, Encoding.UTF8);
            string stripped = Regex.Replace(text, @"<!DOCTYPE[^>\[]*(\[[^\]]*\])?\s*>", string.Empty);
            return new MemoryStream(new UTF8Encoding(false).GetBytes(stripped));
        }

        return base.GetEntity(absoluteUri, role, ofObjectToReturn);
    }
}
