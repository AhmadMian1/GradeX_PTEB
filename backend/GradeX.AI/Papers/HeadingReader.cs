using System.Globalization;
using System.Text.RegularExpressions;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using Line = GradeX.AI.Papers.PaperInterpreter.Line;

namespace GradeX.AI.Papers;

/// <summary>Finds examination details in the lines above the first question.</summary>
internal static partial class HeadingReader
{
    private const int MaximumLines = 30;
    private const double Labelled = 0.95, Recognized = 0.9, Guess = 0.7;
    private const RegexOptions Ignore = RegexOptions.IgnoreCase;
    /// <summary>Where the value of a label ends: at the next label on the same line.</summary>
    private const string Until = @"(?=\s*[,;|(\[]?\s*\b(?:subject|course|paper|code|time|duration|max|total|marks|date|session|technology|trade|roll|examination|year|class|programme|program)\b|\s*[(\[]\s*[A-Z]{2,6}\s?[-:]?\s?\d{3}|\s*$)";

    public static IReadOnlyList<ReadField> Read(List<Line> lines)
    {
        var end = lines.FindIndex(l => Printed.Question().IsMatch(l.Text) || Printed.Part().IsMatch(l.Text) && !Regex.IsMatch(l.Text, @"^\W*part\s*[-:]?\s*[ab]\b\W*$", Ignore));
        var heading = lines.Take(Math.Clamp(end < 0 ? MaximumLines : end, 0, MaximumLines)).ToList();
        if (heading.Count < 3) heading = [.. lines.Take(Math.Min(10, lines.Count))];
        var found = new Dictionary<PaperField, ReadField>();

        // The first match wins, so labelled values come before guesses.
        void Find(PaperField field, double confidence, string pattern, Func<Match, string?> value)
        {
            if (found.ContainsKey(field)) return;
            foreach (var line in heading)
                foreach (Match match in Regex.Matches(line.Text, pattern, Ignore))
                    if (value(match)?.Trim(' ', ':', '-', '.', ',', '"', '(', ')') is { Length: > 0 } text)
                    {
                        found[field] = new ReadField(field, text, Math.Round(Math.Min(confidence, line.Confidence), 3), line.Page, line.Text);
                        return;
                    }
        }
        static string? V(Match m) => m.Groups["v"].Value;

        Find(PaperField.SubjectCode, Labelled, @"\b(?:subject|course|paper)\s*code\s*[-:.]*\s*(?<v>[A-Z]{0,8}\s?[-:]?\s?\d{2,4}[A-Z]?)\b", m => Code(V(m)));
        // "SUBJECT WITH CODE: COMPUTER APPLICATIONS (CIT-214)"
        Find(PaperField.SubjectCode, Labelled, @"\bsubject\s+(?:with|and|&)\s+code\s*[-:.]*[^(\[]{0,120}[(\[]\s*(?<v>[A-Z]{2,6}\s?[-:]?\s?\d{3}[A-Z]?)\s*[)\]]", m => Code(V(m)));
        Find(PaperField.SubjectCode, 0.8, @"\bcode\s*(?:no)?\s*[-:.]*\s*(?<v>[A-Z]{0,8}\s?[-:]?\s?\d{2,4}[A-Z]?)\b", m => Code(V(m)));
        Find(PaperField.SubjectCode, 0.86, @"^\W*(?<v>[A-Z]{2,6}\s?[-:]\s?\d{3})\b", m => Code(V(m)));
        Find(PaperField.SubjectCode, Guess, @"[(\[]\s*(?<v>[A-Z]{2,6}\s?[-:]?\s?\d{3})\s*[)\]]", m => Code(V(m)));

        Find(PaperField.SubjectName, Labelled, @"\b(?:subject|course)(?:\s*(?:name|title)|\s+(?:with|and|&)\s+code)?\s*[-:]\s*(?<v>[A-Z][^:]{2,100}?)" + Until, m => Name(V(m)));
        Find(PaperField.SubjectName, 0.86, @"^\W*[A-Z]{2,6}\s?[-:]\s?\d{3}\s*[-:.]?\s*(?<v>[A-Z][A-Z &,'()./-]{2,100}?)" + Until, m => Name(V(m)));

        Find(PaperField.Technology, Labelled, @"\b(?:technology|trade)\s*[-:]\s*(?<v>[A-Z][^:]{2,100}?)" + Until, m => Name(V(m)));
        Find(PaperField.Technology, 0.8, @"(?:year\s+|^|[,(]\s*)(?<v>[A-Z][A-Z &/-]{2,60}?)\s+technology\b", m => Name(V(m)));

        Find(PaperField.PaperType, Labelled, @"\bpaper\s*(?:type)?\s*[-:.]*\s*[""'(]*\s*(?<v>[AB])\b", m => V(m)?.ToUpperInvariant());
        Find(PaperField.PaperType, Guess, @"\bpart\s*[-:.]*\s*[""'(]*\s*(?<v>[AB])\b", m => V(m)?.ToUpperInvariant());

        Find(PaperField.Duration, Labelled, @"\b(?:time|duration)(?:\s*allowed)?\s*[-:.]*\s*(?<h>\d{1,2})(?:\s*[:.]\s*(?<m>\d{2}))?\s*(?:hours?|hrs?)\b(?:\s*(?:and|&)?\s*(?<m>\d{1,2})\s*min)?", Minutes);
        Find(PaperField.Duration, Labelled, @"\b(?:time|duration)(?:\s*allowed)?\s*[-:.]*\s*(?<m>\d{2,3})\s*min", Minutes);
        Find(PaperField.Duration, 0.8, @"\b(?<h>\d{1,2})(?:\s*[:.]\s*(?<m>\d{2}))?\s*(?:hours?|hrs?)\b", Minutes);

        Find(PaperField.TotalMarks, Labelled, @"\b(?:max(?:imum)?|total|full)\s*\.?\s*marks?\s*[-:.=]*\s*(?<v>\d{1,3})\b", V);
        Find(PaperField.TotalMarks, 0.8, @"\bmarks?\s*[-:=]+\s*(?<v>\d{1,3})\b", V);

        Find(PaperField.ExamDate, Labelled, @"(?<v>\b\d{1,2}(?:st|nd|rd|th)?[\s.,-]*(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*[\s.,-]*\d{4})\b", m => Date(V(m)));
        Find(PaperField.ExamDate, Labelled, @"(?<v>\b(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\s+\d{1,2}(?:st|nd|rd|th)?\s*,?\s*\d{4})\b", m => Date(V(m)));
        Find(PaperField.ExamDate, 0.8, @"(?<v>\b\d{1,2}\s*[-/.]\s*\d{1,2}\s*[-/.]\s*\d{4})\b", m => Date(V(m)));
        Find(PaperField.StartTime, Recognized, @"\b(?<v>\d{1,2}\s*[:.]\s*\d{2}\s*[ap]\.?\s?m)\b", m => Clock(V(m)));

        Find(PaperField.Session, Labelled, @"\b(?:academic\s*)?session\s*[-:.]*\s*(?<v>\d{4}\s*[-/]\s*\d{2,4})\b", m => Years(V(m)));
        Find(PaperField.Session, Guess, @"\b(?<v>20\d{2}\s*[-/]\s*(?:20)?\d{2})\b", m => Years(V(m)));

        Find(PaperField.ExaminationName, Labelled, @"^\W*(?:name\s*of\s*)?examination(?:\s*name)?\s*:\s*(?<v>.{5,150})$", m => Name(V(m)));
        Find(PaperField.ExaminationName, Recognized, @"^\W*(?<v>.{0,100}\bexaminations?\b.{0,20}\b20\d{2}\b(?:\s*[-/]\s*\d{2,4})?)", m => Name(V(m)));
        Find(PaperField.ExaminationName, Guess, @"^\W*(?<v>.{0,100}\b(?:annual|supplementary|examinations?)\b.{0,60})$", m => Name(V(m)));

        Find(PaperField.Programme, Labelled, @"\b(?:programme|program|class)\s*[-:]\s*(?<v>[A-Z][^:]{1,100}?)(?=\s*\b(?:subject|paper|time|marks|session|technology|trade|date)\b|\s*$)", m => Name(V(m)));
        Find(PaperField.Programme, Recognized, @"(?<v>\b(?:diploma\s+(?:of|in)\s+[A-Z]+(?:\s+(?:engineers?|engineering|operations?|technology))?|D\.?A\.?E\b\.?|D\.?\s?Com\b|matric\s+(?:technical|vocational)|certificate\s+(?:of|in)\s+[A-Z]+))", m => Programme(V(m), heading));

        Find(PaperField.Board, Labelled, @"punjab\s+board\s+of\s+technical\s+education|\bP\.?B\.?T\.?E\b", _ => "PBTE Lahore");

        if (Notes(heading) is { } notes) found[PaperField.Instructions] = notes;
        return [.. found.Values.OrderBy(f => f.Field)];
    }

    private static ReadField? Notes(List<Line> heading)
    {
        var start = heading.FindIndex(l => Printed.Note().IsMatch(l.Text));
        if (start < 0) return null;
        var lines = heading.Skip(start).ToList();
        var text = string.Join('\n', lines.Select((l, i) => i == 0 ? Printed.Note().Match(l.Text).Groups["rest"].Value : l.Text)).Trim();
        return text.Length == 0 ? null : new ReadField(PaperField.Instructions, text.Length > 4000 ? text[..4000] : text,
            Math.Round(Math.Min(Labelled, lines.Min(l => l.Confidence)), 3), lines[0].Page, lines[0].Text);
    }

    /// <summary>"MATH 113" and "MATH: 113" become "MATH-113".</summary>
    private static string? Code(string? text) => text is null ? null : Regex.Replace(Regex.Replace(text.ToUpperInvariant(), @"[\s:-]+", "-"), @"^-|-$", "");

    /// <summary>Prints often use capitals throughout; names read better without.</summary>
    private static string? Name(string? text)
    {
        if (text is null) return null;
        text = Regex.Replace(text, @"\s*(session|year)?\s*[-:]?\s*$", "", Ignore).Trim(' ', ',', '-', '.', '_', '*');
        if (text.Any(char.IsLower) || text.Length < 4) return text;
        var title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());
        title = Regex.Replace(title, @"(?<=\s)(Of|In|And|For|The)(?=\s)", m => m.Value.ToLowerInvariant());
        return Regex.Replace(title, @"\b(Dae|Pbte|Dit|I{1,3}|Ii|Iii|Iv)\b", m => m.Value.ToUpperInvariant());
    }

    private static string? Programme(string? text, List<Line> heading)
    {
        if (text is null) return null;
        var name = Regex.IsMatch(text, @"^D\.?A\.?E", Ignore) ? "Diploma of Associate Engineer" : Regex.IsMatch(text, @"^D\.?\s?Com", Ignore) ? "Diploma in Commerce" : Name(text)!;
        var year = heading.Select(l => Regex.Match(l.Text, @"\b(?<v>1\s*st|2\s*nd|3\s*rd|first|second|third)\s*\W{0,2}\s*year\b", Ignore)).FirstOrDefault(m => m.Success);
        return year is null ? name : $"{name}, {char.ToLowerInvariant(year.Groups["v"].Value[0]) switch { '1' or 'f' => "1st", '2' or 's' => "2nd", _ => "3rd" }} Year";
    }

    private static string? Minutes(Match m)
    {
        int.TryParse(m.Groups["h"].Value, out var hours);
        int.TryParse(m.Groups["m"].Value, out var minutes);
        var total = hours * 60 + minutes;
        return total is >= 10 and <= 600 ? total.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string? Date(string? text)
    {
        if (text is null) return null;
        text = Regex.Replace(text, @"(?<=\d)(st|nd|rd|th)\b", "", Ignore);
        string[] formats = ["d MMMM yyyy", "d MMM yyyy", "MMMM d yyyy", "MMM d yyyy", "d M yyyy"];
        text = Regex.Replace(text, @"[\s.,/-]+", " ").Trim();
        return DateOnly.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    private static string? Clock(string? text) => text is not null
        && TimeOnly.TryParseExact(Regex.Replace(text, @"[\s.]+", m => m.Value.Trim() == "." ? ":" : "").ToUpperInvariant().Replace("A:M", "AM").Replace("P:M", "PM"),
            "h:mmtt", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time.ToString("HH:mm", CultureInfo.InvariantCulture) : null;

    /// <summary>"2025/26" becomes "2025-2026".</summary>
    private static string? Years(string? text)
    {
        var parts = Regex.Matches(text ?? "", @"\d+").Select(m => m.Value).ToArray();
        if (parts.Length != 2) return null;
        var second = parts[1].Length == 2 ? parts[0][..2] + parts[1] : parts[1];
        return int.Parse(second) == int.Parse(parts[0]) + 1 ? $"{parts[0]}-{second}" : null;
    }
}
