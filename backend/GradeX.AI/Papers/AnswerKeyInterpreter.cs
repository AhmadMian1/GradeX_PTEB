using System.Globalization;
using System.Text.RegularExpressions;
using GradeX.Application.Common;
using GradeX.Domain.Academics;

namespace GradeX.AI.Papers;

/// <summary>
/// Reads an official answer key by its question numbers: "Q2", "Ans 3", "2(a)", "(ii)" or "b)" start the answer to that
/// question, and everything up to the next number is its answer. A line such as "(i) b (ii) c (iii) a" answers several
/// short questions at once. Only numbers the paper has are followed, so ordinary text that starts with a number stays text.
/// It only suggests: lower confidence and a note mark what a person should look at.
/// </summary>
public sealed partial class AnswerKeyInterpreter : IAnswerKeyInterpreter
{
    private const int MaximumText = 8000;

    private sealed class Collected(KeyQuestion question)
    {
        public KeyQuestion Question { get; } = question;
        public List<(string Text, double Confidence, int Page)> Lines { get; } = [];
        public int Segments { get; set; }
        public bool Inline { get; set; }
    }

    public IReadOnlyList<KeyAnswerReading> ReadAnswers(DocumentText text, IReadOnlyList<KeyQuestion> questions)
    {
        var leaves = new Dictionary<string, KeyQuestion>();
        var nodes = new HashSet<string>();
        foreach (var question in questions)
        {
            var path = Path(question.Number);
            if (path.Count == 0) continue;
            leaves.TryAdd(Key(path), question);
            for (var n = 1; n <= path.Count; n++) nodes.Add(Key(path.Take(n)));
        }

        var found = new Dictionary<int, Collected>();
        Collected Get(KeyQuestion q) => found.TryGetValue(q.Id, out var c) ? c : found[q.Id] = new Collected(q);
        List<string> current = [];
        foreach (var page in text.Pages)
            foreach (var line in page.Lines)
            {
                var t = Tidy(line.Text);
                if (t.Length == 0 || Furniture().IsMatch(t)) continue;

                // "Q1. (i) b (ii) c": the question number may start the line of answers.
                var marker = Marker(t, current, nodes);
                var many = InlineAnswers(t, marker?.Path ?? current, leaves);
                if (many.Count >= 2)
                {
                    current = marker?.Path ?? current;
                    foreach (var (question, answer) in many)
                    {
                        var c = Get(question);
                        (c.Inline, c.Segments) = (true, c.Segments + 1);
                        c.Lines.Add((answer, line.Confidence, page.Number));
                    }
                    continue;
                }

                if (marker is not null)
                {
                    current = marker.Path;
                    t = marker.Rest;
                    if (leaves.TryGetValue(Key(current), out var started)) Get(started).Segments++;
                    if (t.Length == 0) continue;
                }
                if (current.Count > 0 && leaves.TryGetValue(Key(current), out var leaf)) Get(leaf).Lines.Add((t, line.Confidence, page.Number));
            }

        var answers = new List<KeyAnswerReading>();
        foreach (var c in found.Values.Where(c => c.Lines.Count > 0))
        {
            var answer = string.Join("\n", c.Lines.Select(l => l.Text)).Trim();
            if (answer.Length == 0) continue;
            if (answer.Length > MaximumText) answer = answer[..MaximumText];
            var confidence = c.Lines.Average(l => l.Confidence);
            var notes = new List<string>();
            if (c.Segments > 1)
            {
                confidence *= 0.7;
                notes.Add("This question number appears more than once in the file: check the answer was not split or mixed with another.");
            }
            if (c.Inline) notes.Add("Read from a line that answers several questions.");
            else if (answer.Length < 3)
            {
                confidence *= 0.6;
                notes.Add("Very short answer: check it against the file.");
            }
            decimal? value = null;
            string? unit = null;
            if (c.Question.AnswerType == AnswerType.Numerical)
            {
                (value, unit) = FinalValue(answer);
                if (value is null)
                {
                    confidence *= 0.7;
                    notes.Add("No final value was found: enter the numerical answer.");
                }
            }
            answers.Add(new KeyAnswerReading(c.Question.Id, answer, value, unit, Math.Round(Math.Clamp(confidence, 0, 1), 3), c.Lines[0].Page,
                notes.Count == 0 ? null : string.Join(" ", notes)));
        }
        return [.. answers.OrderBy(a => questions.ToList().FindIndex(q => q.Id == a.QuestionId))];
    }

    /// <summary>"2(a)(i)" as ["2", "a", "i"].</summary>
    internal static List<string> Path(string number) =>
        Label().Matches(number.ToLowerInvariant()).Select(m => m.Value.TrimStart('q')).Where(x => x.Length > 0).ToList();

    private static string Key(IEnumerable<string> path) => string.Join("/", path);

    private sealed record Found(List<string> Path, string Rest);

    /// <summary>A question number at the start of the line, when it names a question of this paper.</summary>
    private static Found? Marker(string line, List<string> current, HashSet<string> nodes)
    {
        foreach (var regex in new[] { Prefixed(), Plain() })
        {
            var m = regex.Match(line);
            if (!m.Success) continue;
            List<string> path = [m.Groups["n"].Value.TrimStart('0') is { Length: > 0 } n ? n : "0", .. SubLabels().Matches(m.Groups["subs"].Value).Select(s => s.Groups[1].Value.ToLowerInvariant())];
            if (nodes.Contains(Key(path))) return new Found(path, m.Groups["rest"].Value.Trim());
        }
        var sub = Sub().Match(line);
        if (sub.Success && current.Count > 0)
        {
            var label = sub.Groups["s"].Value.ToLowerInvariant();
            // A child of the current question first, then a sibling, then a sibling of its parent.
            for (var keep = current.Count; keep >= 1; keep--)
            {
                List<string> path = [.. current.Take(keep), label];
                if (nodes.Contains(Key(path))) return new Found(path, sub.Groups["rest"].Value.Trim());
            }
        }
        return null;
    }

    /// <summary>"(i) b (ii) c" or "1-a, 2-c": several short answers on one line, all of them questions of this paper.</summary>
    private static List<(KeyQuestion Question, string Answer)> InlineAnswers(string line, List<string> current, Dictionary<string, KeyQuestion> leaves)
    {
        var matches = Inline().Matches(line);
        if (matches.Count < 2) return [];
        var answers = new List<(KeyQuestion, string)>();
        foreach (Match m in matches)
        {
            var label = (m.Groups["a"].Success ? m.Groups["a"].Value : m.Groups["b"].Value).ToLowerInvariant().TrimStart('0');
            KeyQuestion? question = null;
            for (var keep = current.Count; keep >= 0 && question is null; keep--)
                question = leaves.GetValueOrDefault(Key([.. current.Take(keep), label]));
            if (question is null) return [];
            answers.Add((question, $"({m.Groups["opt"].Value.ToLowerInvariant()})"));
        }
        return answers;
    }

    /// <summary>The last "= 12.5 N" or "Answer: 40 km/h" of a worked solution.</summary>
    internal static (decimal?, string?) FinalValue(string answer)
    {
        var last = FinalValueRegex().Matches(answer).LastOrDefault();
        if (last is null) return (null, null);
        var digits = last.Groups["v"].Value.Replace('−', '-').Replace(',', '.');
        return decimal.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? (value, last.Groups["unit"].Success && last.Groups["unit"].Value.Trim('.') is { Length: > 0 } unit ? unit : null)
            : (null, null);
    }

    private static string Tidy(string text) => Spaces().Replace(text.Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"'), " ").Trim();

    [GeneratedRegex(@"q?\d+|[a-z]+", RegexOptions.IgnoreCase)]
    private static partial Regex Label();
    [GeneratedRegex(@"\(\s*([a-z]{1,4}|\d{1,2})\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex SubLabels();
    [GeneratedRegex(@"^(?:q(?:uestion)?|ans(?:wer)?)\s*(?:no\b\.?|#)?\s*[-:.]?\s*(?<n>\d{1,2})(?![.,]?\d)(?<subs>(?:\s*\(\s*(?:[a-z]{1,4}|\d{1,2})\s*\))*)\s*[-.:)]*\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Prefixed();
    [GeneratedRegex(@"^(?<n>\d{1,2})(?:(?<subs>(?:\s*\(\s*(?:[a-z]{1,4}|\d{1,2})\s*\))+)\s*[-.:)]*|\s*[.):](?!\d))\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Plain();
    [GeneratedRegex(@"^(?:\(\s*(?<s>[a-z]{1,4}|\d{1,2})\s*\)|(?<s>[a-z]{1,4})\s*[).](?=\s))\s*[-.:]?\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Sub();
    [GeneratedRegex(@"(?:\(\s*(?<a>[ivx]{1,5}|\d{1,2})\s*\)|(?<![a-z0-9])(?<b>[ivx]{1,5}|\d{1,2})\s*[-.:)])\s*\(?(?<opt>[a-d])\)?(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex Inline();
    [GeneratedRegex(@"(?:\banswer\b|\bans\b|\bresult\b|=)\s*[:=]?\s*(?<v>[-−]?\d+(?:[.,]\d+)?)\s*(?<unit>[a-zA-Zµ°Ω%/²³\-\.]{1,15})?", RegexOptions.IgnoreCase)]
    private static partial Regex FinalValueRegex();
    [GeneratedRegex(@"^\W*(page\s*\d+(\s*(of|/)\s*\d+)?|\d+\s*of\s*\d+)\W*$", RegexOptions.IgnoreCase)]
    private static partial Regex Furniture();
    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
