using System.Text.RegularExpressions;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using Line = GradeX.AI.Papers.PaperInterpreter.Line;

namespace GradeX.AI.Papers;

/// <summary>Builds parts, questions and subquestions from the lines below the heading.</summary>
internal static class QuestionReader
{
    private const double Reliable = (double)PaperUploadField.ReliableConfidence, Unreadable = 0.3;

    /// <summary>A part or question while its lines are still being read.</summary>
    private sealed class Node
    {
        public string Number = "", Text = "";
        public int Page = 1, Level;
        public double Confidence = 1;
        public int? Attempt;
        public bool Compulsory;
        public decimal? Marks, EachMarks;
        public string? Choice;
        public readonly List<Node> Children = [];
        public readonly List<string> Reasons = [];
        public Node? Parent;
        /// <summary>"Q.1 Answer any twelve": the numbered lines below belong to it.</summary>
        public bool HoldsNumbered;
        /// <summary>Printed as "Q.1" rather than just "1.".</summary>
        public bool HasPrefix;
    }

    public static IReadOnlyList<ReadPart> Read(List<Line> lines)
    {
        var hasParts = lines.Any(l => IsPart(l.Text, out _, out _));
        var parts = new List<Node>();
        Node? part = null, current = null;
        var choices = 0;
        var pendingChoice = false;
        var inNotes = false;

        foreach (var line in lines)
        {
            var text = line.Text;
            if (IsPart(text, out var title, out var rest))
            {
                parts.Add(part = new Node { Number = title, Page = line.Page });
                (current, pendingChoice, inNotes) = (null, false, false);
                ReadDirection(part, rest, asTitle: true);
                continue;
            }
            if (part is null && hasParts) continue;

            if (Printed.Or().IsMatch(text)) { pendingChoice = current is not null; continue; }

            var question = Printed.Question().Match(text);
            var plain = question.Success ? Match.Empty : Printed.PlainQuestion().Match(text);
            if (part is null)
            {
                // Without part headings the questions start at "Q.1", or at "1." outside the notes.
                if (Printed.Note().IsMatch(text)) inNotes = true;
                if (!question.Success && (!plain.Success || plain.Groups["number"].Value != "1" || inNotes && LooksLikeNote(text))) continue;
                parts.Add(part = new Node { Number = "Questions", Page = line.Page });
            }

            var root = Root(current);
            if (question.Success || plain.Success && root is not { HoldsNumbered: true })
            {
                var match = question.Success ? question : plain;
                // A numbered list inside a question restarts at 1; a new question does not.
                if (plain.Success && root is not null && int.Parse(match.Groups["number"].Value) <= NumberOf(part.Children[^1]) && !pendingChoice)
                {
                    root.HoldsNumbered = root.HasPrefix;
                    current = AddSub(root, match.Groups["number"].Value, match.Groups["rest"].Value, line, 2);
                    continue;
                }
                current = Add(part, match.Groups["number"].Value, line, 1);
                current.HasPrefix = question.Success;
                LinkChoice(part.Children);
                AddText(current, match.Groups["rest"].Value, line, ref current);
                continue;
            }
            if (plain.Success)
            {
                current = AddSub(root!, plain.Groups["number"].Value, plain.Groups["rest"].Value, line, 2);
                continue;
            }

            if (current is null)
            {
                ReadDirection(part, text, asTitle: false);
                continue;
            }
            if (Printed.Options().IsMatch(text) && !pendingChoice) { Append(current, text, line); continue; }
            var sub = Printed.Sub().Match(text);
            if (sub.Success && TryLevel(current, sub.Groups["number"].Value.ToLowerInvariant(), out var parent, out var level))
            {
                current = AddSub(parent, sub.Groups["number"].Value.ToLowerInvariant(), sub.Groups["rest"].Value, line, level);
                LinkChoice(parent.Children);
                continue;
            }
            if (pendingChoice)
            {
                // The alternative is printed without a number of its own.
                var previous = part.Children[^1];
                current = Add(part, previous.Number + "-OR", line, 1);
                current.Reasons.Add("this alternative has no printed number");
                LinkChoice(part.Children);
            }
            Append(current, text, line);
        }

        foreach (var p in parts) Finish(p);
        return [.. parts.Where(p => p.Children.Count > 0).Select(ToPart)];

        void LinkChoice(List<Node> siblings)
        {
            if (!pendingChoice) return;
            pendingChoice = false;
            if (siblings.Count < 2) return;
            siblings[^1].Choice = siblings[^2].Choice ??= $"Choice {++choices}";
        }
    }

    private static bool IsPart(string text, out string title, out string rest)
    {
        (title, rest) = ("", "");
        if (Printed.Part().Match(text) is { Success: true } part)
        {
            // "Part (a) of the circuit…" inside a sentence is not a heading.
            rest = part.Groups["rest"].Value;
            if (rest.Length > 0 && char.IsLower(rest[0]) && !Printed.Direction().IsMatch(rest)) return false;
            var kind = part.Groups["kind"].Value;
            title = $"{char.ToUpperInvariant(kind[0])}{kind[1..].ToLowerInvariant()} {part.Groups["number"].Value.ToUpperInvariant()}";
            return true;
        }
        if (Printed.NamedPart().Match(text) is not { Success: true } named) return false;
        title = char.ToUpperInvariant(named.Groups["title"].Value[0]) + named.Groups["title"].Value[1..].ToLowerInvariant();
        rest = named.Groups["rest"].Value;
        return true;
    }

    private static bool LooksLikeNote(string text) => Printed.Direction().IsMatch(text) && !text.EndsWith('?');
    private static Node? Root(Node? node) => node is null ? null : node.Level <= 1 ? node : Root(node.Parent);
    private static int NumberOf(Node node) => int.TryParse(Regex.Match(node.Number, @"^\d+").Value, out var n) ? n : 0;

    private static Node Add(Node parent, string number, Line line, int level)
    {
        var node = new Node { Number = number, Page = line.Page, Confidence = line.Confidence, Level = level, Parent = level == 1 ? null : parent };
        parent.Children.Add(node);
        return node;
    }

    private static Node AddSub(Node parent, string number, string text, Line line, int level)
    {
        var node = Add(parent, number, line, level);
        Node? unused = node;
        AddText(node, text, line, ref unused);
        return unused!;
    }

    /// <summary>Handles "Q2 (a) Explain…", where the first subquestion shares the line.</summary>
    private static void AddText(Node node, string text, Line line, ref Node? current)
    {
        if (node.Level < Question.MaximumDepth && !Printed.Options().IsMatch(text) && Regex.IsMatch(text, @"^\(\s*(a|i)\s*\)", RegexOptions.IgnoreCase))
        {
            var sub = Printed.Sub().Match(text);
            if (sub.Success) { current = AddSub(node, sub.Groups["number"].Value.ToLowerInvariant(), sub.Groups["rest"].Value, line, node.Level + 1); return; }
        }
        Append(node, text, line);
    }

    private static void Append(Node node, string text, Line line)
    {
        if (line.Confidence < Unreadable && node.Text.Length > 0)
        {
            node.Reasons.Add("a line near it could not be read");
            return;
        }
        node.Confidence = Math.Min(node.Confidence, line.Confidence);
        if (Printed.Product().Match(text) is { Success: true } product && product.Groups["total"].Value != "0")
        {
            node.Attempt = AnyOf(text) ?? node.Attempt;
            SetMarks(node, product);
            text = text.Remove(product.Index, product.Length).Trim();
        }
        else if (Printed.TrailingMarks().Match(text) is { Success: true, Index: > 0 } marks)
        {
            node.Marks = decimal.Parse(marks.Groups["marks"].Value, System.Globalization.CultureInfo.InvariantCulture);
            text = text[..marks.Index].TrimEnd();
        }
        if (node.Level == 1 && node.Children.Count == 0 && AnyOf(text) is { } any && Printed.Direction().IsMatch(text)) (node.Attempt, node.HoldsNumbered) = (any, true);
        if (node.Level == 1 && node.Attempt is not null && node.EachMarks is not null) node.HoldsNumbered = true;
        if (node.Level == 1 && Regex.IsMatch(text, @"\bcompulsory\b", RegexOptions.IgnoreCase)) node.Compulsory = true;
        if (text.Length > 0) node.Text = node.Text.Length == 0 ? text : $"{node.Text}\n{text}";
    }

    /// <summary>"Attempt any 5 questions. Each carries 4 marks. 5 x 4 = 20", spread over any number of lines.</summary>
    private static void ReadDirection(Node part, string text, bool asTitle)
    {
        if (text.Length == 0) return;
        part.Attempt = AnyOf(text) ?? part.Attempt;
        if (Printed.Product().Match(text) is { Success: true } product)
        {
            SetMarks(part, product);
            text = text.Remove(product.Index, product.Length).Trim(' ', '(', ')', '[', ']', '-', ',');
        }
        else if (Printed.Each().Match(text) is { Success: true } each) part.EachMarks = decimal.Parse(each.Groups["marks"].Value);
        else if (Regex.Match(text, @"\b(?:marks?\s*[-:=]*\s*(?<v>\d{1,3})|(?<v>\d{1,3})\s*marks?)\b", RegexOptions.IgnoreCase) is { Success: true } total)
        {
            part.Marks = decimal.Parse(total.Groups["v"].Value);
            if (asTitle) text = text.Remove(total.Index, total.Length).Trim(' ', '(', ')', '[', ']', '-', ',', ':');
        }
        if (text.Length == 0) return;
        if (asTitle && !Printed.Direction().IsMatch(text) && text.Length <= 80) part.Number = $"{part.Number}: {text}";
        else part.Text = part.Text.Length == 0 ? text : $"{part.Text}\n{text}";
    }

    private static int? AnyOf(string text) => Printed.Any().Match(text) is { Success: true } any ? Printed.Number(any.Groups["n"].Value) : null;

    private static void SetMarks(Node node, Match product)
    {
        int a = int.Parse(product.Groups["a"].Value), b = int.Parse(product.Groups["b"].Value), total = int.Parse(product.Groups["total"].Value);
        node.Marks = total;
        node.EachMarks = a * b != total ? null : node.Attempt == b ? a : b;
        if (a * b != total) node.Reasons.Add($"the paper says {a} x {b} = {total}");
    }

    /// <summary>The existing subquestion styles of a question decide whether "(i)" follows "(h)" or starts a deeper level.</summary>
    private static bool TryLevel(Node current, string number, out Node parent, out int level)
    {
        (parent, level) = (current, 0);
        var chain = new List<Node>();
        for (var node = current; node is not null; node = node.Parent) chain.Insert(0, node);
        // Continue an open list first.
        for (var i = chain.Count - 1; i > 0; i--)
            if (Follows(chain[i].Number, number)) { (parent, level) = (chain[i - 1], i + 1); return true; }
        if (number is not ("a" or "i") || chain.Count >= Question.MaximumDepth) return false;
        (parent, level) = (current, chain.Count + 1);
        return true;
    }

    private static readonly string[] Roman = ["i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x", "xi", "xii", "xiii", "xiv", "xv", "xvi"];
    private static bool Follows(string previous, string next)
    {
        // One skipped entry still counts, because OCR can miss a line.
        if (Array.IndexOf(Roman, previous) is >= 0 and var i && Array.IndexOf(Roman, next) is >= 0 and var j) return j - i is 1 or 2;
        return previous.Length == 1 && next.Length == 1 && char.IsAsciiLetter(previous[0]) && next[0] - previous[0] is 1 or 2;
    }

    private static void Finish(Node part)
    {
        if (part.Children.Count == 0) return;
        var slots = part.Children.GroupBy(q => q.Choice ?? "\0" + q.Number).Count();
        if (part.EachMarks is null && part.Marks is { } total && part.Children.All(q => q.Marks is null) && total % (part.Attempt ?? slots) == 0) part.EachMarks = total / (part.Attempt ?? slots);

        var previous = 0;
        foreach (var question in part.Children)
        {
            var number = NumberOf(question);
            if (previous > 0 && question.Choice is null && number != previous + 1) question.Reasons.Add($"the numbering goes from {previous} to {number}");
            previous = number;
            if (question.Marks is null && part.EachMarks is { } each) question.Marks = each;
            Finish(question, question.Marks);
        }
        if (part.Marks is null && part.Children.All(q => q.Marks is not null))
        {
            var bySlot = part.Children.GroupBy(q => q.Choice ?? "\0" + q.Number).Select(g => g.First().Marks!.Value).ToList();
            part.Marks = part.Attempt is { } n && n < slots ? bySlot.OrderDescending().Take(n).Sum() : bySlot.Sum();
        }
        if (part.Attempt == slots) part.Attempt = null;
    }

    private static void Finish(Node question, decimal? marks)
    {
        if (question.Children.Count > 0)
        {
            var slots = question.Attempt is { } n && n < question.Children.Count ? n : question.Children.Count;
            if (question.Children.All(c => c.Marks is null))
            {
                if (question.EachMarks is { } each) foreach (var child in question.Children) child.Marks = each;
                else if (marks is { } total && total * 2 % slots == 0)
                    foreach (var child in question.Children) { child.Marks = total / slots; child.Reasons.Add("the marks were divided equally"); }
            }
            if (question.Attempt == question.Children.Count) question.Attempt = null;
            if (question.Marks is null && question.Children.All(c => c.Marks is not null)) question.Marks = question.Children.Take(slots).Sum(c => c.Marks!.Value);
            foreach (var child in question.Children) Finish(child, child.Marks);
        }
        if (question.Marks is null) question.Reasons.Add("no marks were found");
        if (question.Text.Length == 0 && question.Children.Count > 0) question.Text = "Answer the following.";
        if (question.Text.Length == 0) question.Reasons.Add("no text was found");
        if (question.Confidence < Reliable) question.Reasons.Add($"the text was read with only {question.Confidence:P0} certainty");
        if (Regex.IsMatch(question.Text, @"\b(figure|fig\.|table|circuit shown|shown below|given below|following (figure|diagram|table))\b", RegexOptions.IgnoreCase))
            question.Reasons.Add("it refers to a figure or table, which is not extracted");
        if (Regex.IsMatch(question.Text, @"[∫√∑≤≥±^²³]|[a-z)]\?\s*[-+=)]|\b(dy|dx)\b|\b[a-z]\s?[²³]|\b[xy]2\b|(?<!\w)[a-z]\s?\(\s?[a-z]\s?\)\s?=")) question.Reasons.Add("it contains a formula");
    }

    private static ReadPart ToPart(Node p) => new(Cut(p.Number, 200), p.Text.Length == 0 ? null : Cut(p.Text, 2000), p.Marks ?? 0, p.Attempt, [.. p.Children.Select(ToQuestion)]);

    private static ReadQuestion ToQuestion(Node q) => new(Cut(q.Number, 10), q.Text.Length == 0 ? "(no text was read)" : Cut(q.Text, 4000), GuessType(q), q.Marks ?? 0, q.Choice, q.Compulsory,
        q.Children.Count == 0 ? null : q.Attempt, q.Page, q.Confidence,
        q.Reasons.Count == 0 ? null : Cut(Capitalize(string.Join("; ", q.Reasons.Distinct())) + ".", 500), [.. q.Children.Select(ToQuestion)]);

    private static AnswerType GuessType(Node q) =>
        Regex.IsMatch(q.Text, @"^\W*(draw|sketch)\b|\b(draw|sketch)\b.{0,40}\b(diagram|circuit|view|figure|section|elevation|plan)\b", RegexOptions.IgnoreCase) ? AnswerType.Diagram
        : Regex.IsMatch(q.Text, @"\b(calculate|find|solve|determine|compute|evaluate|convert)\b", RegexOptions.IgnoreCase) && q.Text.Any(char.IsDigit) ? AnswerType.Numerical
        : q.Marks > 5 ? AnswerType.Long : AnswerType.Short;

    private static string Cut(string text, int maximum) => text.Length <= maximum ? text : text[..maximum];
    private static string Capitalize(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
