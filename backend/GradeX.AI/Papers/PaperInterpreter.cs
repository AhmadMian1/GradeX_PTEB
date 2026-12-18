using System.Text.RegularExpressions;
using GradeX.Application.Common;

namespace GradeX.AI.Papers;

/// <summary>
/// Reads question papers by their printed conventions: labels such as "Time Allowed" in the heading, "Part I" and
/// "Attempt any 5" above groups of questions, "5 x 4 = 20" for marks. Anything unusual is marked for review.
/// </summary>
public sealed class PaperInterpreter : IPaperInterpreter
{
    internal sealed record Line(string Text, double Confidence, int Page);

    public IReadOnlyList<ReadField> ReadFields(DocumentText text) => HeadingReader.Read(Lines(text));
    public IReadOnlyList<ReadPart> ReadQuestions(DocumentText text) => QuestionReader.Read(Lines(text));

    private static List<Line> Lines(DocumentText text) =>
        [.. text.Pages.SelectMany(p => p.Lines.Select(l => new Line(Tidy(l.Text), l.Confidence, p.Number))).Where(l => l.Text.Length > 0 && !IsFurniture(l.Text))];

    private static string Tidy(string text) => Regex.Replace(text.Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"')
        .Replace('–', '-').Replace('—', '-'), @"\s+", " ").Trim(' ', '|', '_');

    /// <summary>Page numbers, "P.T.O." and ornamental lines.</summary>
    private static bool IsFurniture(string text) =>
        !text.Any(char.IsLetterOrDigit) || Regex.IsMatch(text, @"^\W*(page\s*\d+(\s*(of|/)\s*\d+)?|\d+\s*of\s*\d+|p\.?\s*t\.?\s*o\.?|the end|end of (the )?paper|good luck)\W*$", RegexOptions.IgnoreCase);
}

internal static partial class Printed
{
    /// <summary>"Part I", "SECTION - B", "Subjective Part".</summary>
    [GeneratedRegex(@"^\W*(?<kind>part|section)\s*[-:. ""']*\s*(?<number>i{1,3}|iv|v|vi{0,3}|[1-9]|[a-e])\b[""')]*\s*[-:.)]*\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    public static partial Regex Part();
    [GeneratedRegex(@"^\W*(?<title>(objective|subjective)\s*(part|type|section))\b\s*[-:.]*\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    public static partial Regex NamedPart();

    [GeneratedRegex(@"^q(uestion)?\s*\.?\s*(no\b\.?)?\s*[-:]?\s*(?<number>\d{1,2})\s*[-.:)]*\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    public static partial Regex Question();
    [GeneratedRegex(@"^(?<number>\d{1,2})\s*[.):,]\s*(?<rest>\D.*|\d+[^.)\d].*)$")]
    public static partial Regex PlainQuestion();
    [GeneratedRegex(@"^\(?(?<number>[a-z]|[ivx]{2,4})\s*(\)\s*[.:]?|\.)\s*(?<rest>\S.*)$", RegexOptions.IgnoreCase)]
    public static partial Regex Sub();
    /// <summary>Two or more lettered options on one line, as in multiple choice questions.</summary>
    [GeneratedRegex(@"\(?\b[a-e]\s*\).+\(?\b[b-f]\s*\)", RegexOptions.IgnoreCase)]
    public static partial Regex Options();
    [GeneratedRegex(@"^\W*or\W*$", RegexOptions.IgnoreCase)]
    public static partial Regex Or();

    /// <summary>"5 x 4 = 20".</summary>
    [GeneratedRegex(@"[\[(]?\s*(?<a>\d{1,2})\s*[x×*]\s*(?<b>\d{1,2})\s*=\s*(?<total>\d{1,3})\s*[\])]?", RegexOptions.IgnoreCase)]
    public static partial Regex Product();
    [GeneratedRegex(@"\b(each|every)\b.{0,40}?\b(?<marks>\d{1,2})\s*marks?|(?<marks>\d{1,2})\s*marks?\s*(for\s*)?each|\bcarr(y|ies)\s*(?<marks>\d{1,2})\s*marks?", RegexOptions.IgnoreCase)]
    public static partial Regex Each();
    /// <summary>"(4)", "[04 marks]" or "4 marks" at the end of a line.</summary>
    [GeneratedRegex(@"\s*(?:[\[(]\s*(?:marks?\s*[:=]?\s*)?(?<marks>\d{1,2}(?:\.5)?)\s*(?:marks?|m)?\s*[\])]|\b(?<marks>\d{1,2}(?:\.5)?)\s*marks?)\s*\.?$", RegexOptions.IgnoreCase)]
    public static partial Regex TrailingMarks();

    [GeneratedRegex(@"\b(?:any|only)\s+(?<n>\d{1,2}|[a-z]+)\b(?:\s*\(\s*\d{1,2}\s*\))?|\b(?:attempt|answer|solve)\s+(?<n>\d{1,2}|two|three|four|five|six|seven|eight|nine|ten)\s+(?:questions?|parts?)", RegexOptions.IgnoreCase)]
    public static partial Regex Any();
    [GeneratedRegex(@"\b(attempt|answer|solve)\s+(all|every)\b|\ball\s+(the\s+)?questions?\b|\bcompulsory\b", RegexOptions.IgnoreCase)]
    public static partial Regex All();
    [GeneratedRegex(@"\b(attempt|answer|solve|write|note|instructions?|choose|tick|carr(y|ies)|compulsory)\b", RegexOptions.IgnoreCase)]
    public static partial Regex Direction();

    [GeneratedRegex(@"^\W*(note|instructions?|general instructions?)\b\s*[-:.]*\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    public static partial Regex Note();

    private static readonly string[] Words = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen"];
    public static int? Number(string word) => int.TryParse(word, out var n) ? n : Array.IndexOf(Words, word.ToLowerInvariant()) is > 0 and var i ? i : null;
}
