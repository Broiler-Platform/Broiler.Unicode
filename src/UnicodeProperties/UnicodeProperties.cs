namespace Broiler.Unicode.Properties;

/// <summary>
/// Lookup of Unicode code-point sets for the binary properties supported by
/// ECMAScript regular-expression Unicode property escapes (<c>\p{…}</c>/<c>\P{…}</c>),
/// backed by compact range tables generated from the Unicode Character Database 17.0.0.
/// No data is read from disk and there is no native dependency.
/// </summary>
/// <remarks>
/// <para>
/// <b>Warning: these lookups match names loosely</b> - ignoring case, <c>_</c>, spaces and <c>-</c> - which
/// ECMA-262's UnicodeMatchProperty and UnicodeMatchPropertyValue forbid, so <c>\p{letter}</c> and
/// <c>\p{lu}</c> resolve here and are a <c>SyntaxError</c> in the language. Each call returns an array of
/// its own, so no caller can change what the next one receives (item U2). An ECMAScript engine uses
/// <c>Broiler.Unicode.Algorithms</c>' exact lookup instead (<c>UnicodeProperties.TryResolve</c>), which
/// admits exactly the names and aliases the specification's tables admit and answers immutable sets.
/// </para>
/// <para>
/// These lookups are obsolete since 2026-12-27: neither engine nor <c>Broiler.Regex</c> uses them any more. They stay for
/// other consumers and are not removed yet (Broiler.Unicode's roadmap, item U1). Their data is Unicode 17.0.0,
/// <see cref="UnicodeVersion"/>.
/// </para>
/// </remarks>
public static class UnicodeProperties
{
    private static readonly Dictionary<string, (int Lo, int Hi)[]> BinaryCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int Lo, int Hi)[]> ScriptCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int Lo, int Hi)[]> ScriptExtensionsCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int Lo, int Hi)[]> GeneralCategoryCache = new(StringComparer.Ordinal);
    private static readonly object Gate = new();

    // The four lookups are obsolete since 2026-12-27, by the owner's decision: no engine uses them any more.
    private const string LooseLookup =
        "Matches names loosely, which ECMA-262 forbids. Use UnicodeProperties.TryResolve of Broiler.Unicode.Algorithms.";

    /// <summary>The Unicode version of the range tables these lookups read.</summary>
    public const string UnicodeVersion = "17.0.0";

    /// <summary>
    /// Returns the sorted, non-overlapping code-point ranges for the named binary
    /// Unicode property, or <c>null</c> when the name is not a supported binary
    /// property. The name is matched loosely (case-insensitive, ignoring <c>_</c>,
    /// spaces and <c>-</c>), so both canonical names (e.g. <c>Alphabetic</c>) and the
    /// ECMAScript aliases (e.g. <c>Alpha</c>) resolve to the same set.
    /// </summary>
    [Obsolete(LooseLookup)]
    public static (int Lo, int Hi)[]? GetBinaryProperty(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        return Lookup(name, BinaryCache, BinaryPropertyData.Ranges);
    }

    /// <summary>
    /// Returns the code-point ranges for the named Unicode <c>Script</c> value (matched
    /// loosely, accepting the short script code or the long name), or <c>null</c> when
    /// the name is not a known script.
    /// </summary>
    [Obsolete(LooseLookup)]
    public static (int Lo, int Hi)[]? GetScript(string name)
        => Lookup(name, ScriptCache, ScriptData.Ranges);

    /// <summary>
    /// Returns the code-point ranges for the named Unicode <c>Script_Extensions</c>
    /// value (a code point matches when the script is in its script-extension set), or
    /// <c>null</c> when the name is not a known script.
    /// </summary>
    [Obsolete(LooseLookup)]
    public static (int Lo, int Hi)[]? GetScriptExtensions(string name)
        => Lookup(name, ScriptExtensionsCache, ScriptExtensionsData.Ranges);

    /// <summary>
    /// Returns the code-point ranges for the named Unicode <c>General_Category</c> value
    /// — a specific category (<c>Lu</c>), a group (<c>L</c>, <c>LC</c>), or a long
    /// name/alias (<c>Uppercase_Letter</c>, <c>digit</c>) — or <c>null</c> when the name
    /// is not a known category.
    /// </summary>
    [Obsolete(LooseLookup)]
    public static (int Lo, int Hi)[]? GetGeneralCategory(string name)
        => Lookup(name, GeneralCategoryCache, GeneralCategoryData.Ranges);

    private static (int Lo, int Hi)[]? Lookup(
        string name,
        Dictionary<string, (int Lo, int Hi)[]> cache,
        Dictionary<string, string> table)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        var key = Normalize(name);
        lock (Gate)
        {
            if (!cache.TryGetValue(key, out var ranges))
            {
                if (!table.TryGetValue(key, out var encoded))
                    return null;

                ranges = Parse(encoded);
                cache[key] = ranges;
            }

            // A copy: the cached array is shared, and a caller that changed it would change the next
            // caller's answer (Broiler.Unicode's roadmap, item U2).
            return ranges.Length == 0 ? ranges : ((int Lo, int Hi)[])ranges.Clone();
        }
    }

    private static string Normalize(string s)
    {
        var buffer = new char[s.Length];
        var n = 0;
        foreach (var ch in s)
        {
            if (ch is '_' or ' ' or '-')
                continue;
            buffer[n++] = char.ToLowerInvariant(ch);
        }
        return new string(buffer, 0, n);
    }

    private static (int Lo, int Hi)[] Parse(string encoded)
    {
        if (encoded.Length == 0)
            return Array.Empty<(int, int)>();

        var count = 1;
        foreach (var ch in encoded)
        {
            if (ch == ',')
                count++;
        }

        var result = new (int Lo, int Hi)[count];
        var index = 0;
        var start = 0;
        for (var i = 0; i <= encoded.Length; i++)
        {
            if (i != encoded.Length && encoded[i] != ',')
                continue;

            var span = encoded.AsSpan(start, i - start);
            var dash = span.IndexOf('-');
            if (dash < 0)
            {
                var cp = ParseHex(span);
                result[index++] = (cp, cp);
            }
            else
            {
                var lo = ParseHex(span[..dash]);
                var hi = ParseHex(span[(dash + 1)..]);
                result[index++] = (lo, hi);
            }

            start = i + 1;
        }

        return result;
    }

    private static int ParseHex(ReadOnlySpan<char> span)
    {
        var value = 0;
        foreach (var ch in span)
        {
            value = (value << 4) + (ch <= '9' ? ch - '0' : (char.ToLowerInvariant(ch) - 'a') + 10);
        }
        return value;
    }
}
