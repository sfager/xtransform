using System.Text;
using XTransform.Xdm;

namespace XTransform.Xslt.Instructions;

/// <summary>XSLT 2.0 §5.7.2: turns the items of a sequence constructor into one string (value-of, comment, processing-instruction).</summary>
internal static class SimpleContent
{
    /// <summary>
    /// Zero-length text nodes are dropped, adjacent text nodes are merged, and the string value of each remaining item
    /// is joined with <paramref name="separator"/>.
    /// </summary>
    public static string Join(IXdmIterator items, string separator)
    {
        StringBuilder sb = new StringBuilder();
        bool any = false;
        bool lastWasText = false;
        XdmItem? item;
        while ((item = items.Next()) is not null)
        {
            bool isText = item is XdmNode { NodeKind: XdmNodeKind.Text };
            string value = item.GetStringValue();
            if (isText && value.Length == 0)
            {
                continue;
            }

            if (any && !(isText && lastWasText))
            {
                sb.Append(separator);
            }

            sb.Append(value);
            any = true;
            lastWasText = isText;
        }

        return sb.ToString();
    }
}
