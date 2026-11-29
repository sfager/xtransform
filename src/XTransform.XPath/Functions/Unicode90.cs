// Unicode 9.0 general categories for the regex dialect's \p{..} and \P{..} (F&O §7.6.1; XML Schema Part 2, Appendix F).
// The categories are fixed at Unicode 9.0, the version the conformance suite is written against, so a pattern means the
// same on every .NET runtime; the data is generated into Unicode90Data (eng/generate-unicode9-tables.ps1).

using System;
using System.Collections.Generic;

namespace XTransform.XPath.Functions;

internal static class Unicode90
{
    /// <summary>
    /// The code points (basic plane and supplementary planes, surrogates excluded) in the general category
    /// <paramref name="name"/> (<c>L</c>, <c>Lu</c>, <c>LC</c>, …), as normalised ranges, or null when it is not a category.
    /// </summary>
    public static List<CodePointRange>? Ranges(string name)
    {
        string[]? members = Members(name);
        if (members is null)
        {
            return null;
        }

        string[] names = Unicode90Data.Names;
        bool[] wanted = new bool[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            wanted[i] = Array.IndexOf(members, names[i]) >= 0;
        }

        int[] starts = Unicode90Data.Starts;
        sbyte[] cats = Unicode90Data.Cats;
        List<CodePointRange> ranges = new List<CodePointRange>();
        for (int i = 0; i < starts.Length; i++)
        {
            if (cats[i] < 0 || !wanted[cats[i]])
            {
                continue;
            }

            int first = starts[i];
            int last = (i + 1 < starts.Length ? starts[i + 1] : 0x110000) - 1;
            if (ranges.Count > 0 && ranges[ranges.Count - 1].Last + 1 == first)
            {
                ranges[ranges.Count - 1] = new CodePointRange(ranges[ranges.Count - 1].First, last);
            }
            else
            {
                ranges.Add(new CodePointRange(first, last));
            }
        }

        return ranges;
    }

    private static string[]? Members(string name)
    {
        switch (name)
        {
            case "L": return new[] { "Lu", "Ll", "Lt", "Lm", "Lo" };
            case "LC": return new[] { "Lu", "Ll", "Lt" };
            case "M": return new[] { "Mn", "Mc", "Me" };
            case "N": return new[] { "Nd", "Nl", "No" };
            case "P": return new[] { "Pc", "Pd", "Ps", "Pe", "Pi", "Pf", "Po" };
            case "S": return new[] { "Sm", "Sc", "Sk", "So" };
            case "Z": return new[] { "Zs", "Zl", "Zp" };
            case "C": return new[] { "Cc", "Cf", "Co", "Cn" };

            // The surrogates are not characters of an XML string, so Cs is empty here.
            case "Cs": return Array.Empty<string>();
            default: return Array.IndexOf(Unicode90Data.Names, name) >= 0 ? new[] { name } : null;
        }
    }
}
