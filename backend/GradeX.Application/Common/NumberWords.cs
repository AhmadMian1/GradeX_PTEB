namespace GradeX.Application.Common;

/// <summary>
/// Turns a roll number written in words into digits. Candidates write it digit by digit ("two four one zero five six") or
/// as a number in the South Asian system ("two lakh forty one thousand fifty six"). Small spelling slips are forgiven.
/// </summary>
public static class NumberWords
{
    private static readonly Dictionary<string, int> Digits = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zero"] = 0, ["oh"] = 0, ["nil"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5,
        ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9
    };
    private static readonly Dictionary<string, int> Small = new(Digits, StringComparer.OrdinalIgnoreCase)
    {
        ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16,
        ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fourty"] = 40,
        ["fifty"] = 50, ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90
    };
    private static readonly Dictionary<string, long> Scales = new(StringComparer.OrdinalIgnoreCase)
    {
        ["hundred"] = 100, ["thousand"] = 1_000, ["lakh"] = 100_000, ["lac"] = 100_000, ["lakhs"] = 100_000, ["million"] = 1_000_000, ["crore"] = 10_000_000
    };

    /// <summary>The number as digits, or null when the words are not a number.</summary>
    public static string? ToDigits(string? words)
    {
        if (string.IsNullOrWhiteSpace(words)) return null;
        var tokens = words.Split([' ', '-', ',', '.', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Where(t => !t.Equals("and", StringComparison.OrdinalIgnoreCase))
            .Select(Closest).ToList();
        if (tokens.Count == 0 || tokens.Any(t => t is null)) return null;
        if (tokens.All(t => Digits.ContainsKey(t!))) return string.Concat(tokens.Select(t => Digits[t!]));

        long total = 0, current = 0;
        foreach (var token in tokens)
        {
            if (Small.TryGetValue(token!, out var value)) current += value;
            else if (token!.Equals("hundred", StringComparison.OrdinalIgnoreCase)) current = Math.Max(1, current) * 100;
            else
            {
                total += Math.Max(1, current) * Scales[token];
                current = 0;
            }
        }
        return (total + current).ToString();
    }

    private static string? Closest(string token)
    {
        if (Small.ContainsKey(token) || Scales.ContainsKey(token)) return token;
        if (token.Length < 4) return null;
        var known = Small.Keys.Concat(Scales.Keys).Select(k => (Word: k, Distance: Distance(k, token.ToLowerInvariant()))).OrderBy(k => k.Distance).First();
        return known.Distance <= 1 ? known.Word : null;
    }

    private static int Distance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            previous = current;
        }
        return previous[b.Length];
    }
}
