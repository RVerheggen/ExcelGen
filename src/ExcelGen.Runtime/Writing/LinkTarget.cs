using System;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Decides which addresses become clickable. Others are written as text.
/// </summary>
internal static class LinkTarget
{
    /// <summary>The longest text that a formula in Excel can contain.</summary>
    public const int MaximumLength = 255;

    /// <summary>
    /// Returns the address for the link, or null when it should not or cannot be clickable. Exported data may come
    /// from others, so addresses that open local files, network shares or programs are not clickable.
    /// </summary>
    public static string? Get(Uri value)
    {
        if (!value.IsAbsoluteUri || value.Scheme is not ("http" or "https" or "mailto"))
            return null;

        // The encoded address is a new string, so only ask for it when needed.
        var address = IsEncoded(value.OriginalString) ? value.OriginalString : value.AbsoluteUri;
        return address.Length <= MaximumLength ? address : null;
    }

    private static bool IsEncoded(string address)
    {
        foreach (var character in address)
        {
            if (character is <= ' ' or '"' or '\\' or >= '\u007F')
                return false;
        }

        return true;
    }
}
