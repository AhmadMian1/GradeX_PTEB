namespace GradeX.Domain.Academics;

/// <summary>Checks that the marks and attempt rules of a paper add up. Used while drafting and before approval.</summary>
public static class PaperRules
{
    /// <summary>Leaves are the questions that receive answers and marks.</summary>
    public static IEnumerable<Question> Leaves(PaperVersion version) =>
        version.Parts.OrderBy(p => p.SortOrder).SelectMany(p => Roots(p)).SelectMany(Leaves);

    public static IEnumerable<Question> Roots(PaperPart part) =>
        part.Questions.Where(q => q.ParentId is null && q.Parent is null).OrderBy(q => q.SortOrder);

    private static IEnumerable<Question> Leaves(Question q) =>
        q.Children.Count == 0 ? [q] : q.Children.OrderBy(c => c.SortOrder).SelectMany(Leaves);

    /// <summary>"2(a)(i)".</summary>
    public static string FullNumber(Question q) => q.Parent is null ? q.Number : $"{FullNumber(q.Parent)}({q.Number})";

    /// <summary>Alternatives count once, because the candidate answers one of them.</summary>
    public static int CountSlots(IEnumerable<Question> siblings) =>
        siblings.GroupBy(q => q.ChoiceGroup ?? $"\0{q.Number}").Count();

    /// <summary>
    /// The questions whose marks count and their total. Where a candidate answered more than the paper asks for, the best
    /// answers count; compulsory questions always do.
    /// </summary>
    public static (decimal Total, HashSet<int> Counted) Total(PaperVersion version, IReadOnlyDictionary<int, decimal> marks)
    {
        var counted = new HashSet<int>();
        var total = 0m;
        foreach (var part in version.Parts)
        {
            var (sum, questions) = Best([.. Roots(part)], part.AttemptCount, marks);
            total += sum;
            counted.UnionWith(questions);
        }
        return (total, counted);
    }

    private static (decimal Marks, IEnumerable<int> Counted) Best(IReadOnlyList<Question> siblings, int? attemptCount, IReadOnlyDictionary<int, decimal> marks)
    {
        // One entry per slot: the better of its alternatives.
        var slots = siblings.GroupBy(q => q.ChoiceGroup ?? $"\0{q.Number}").Select(g => (
            Best: g.Select(q => q.Children.Count == 0
                ? (Marks: marks.GetValueOrDefault(q.Id), Counted: (IEnumerable<int>)[q.Id])
                : Best([.. q.Children.OrderBy(c => c.SortOrder)], q.AttemptCount, marks)).MaxBy(x => x.Marks),
            Compulsory: g.Any(q => q.IsCompulsory))).ToList();
        if (attemptCount is { } attempt && attempt < slots.Count)
        {
            var compulsory = slots.Where(s => s.Compulsory).ToList();
            slots = [.. compulsory, .. slots.Where(s => !s.Compulsory).OrderByDescending(s => s.Best.Marks).Take(Math.Max(0, attempt - compulsory.Count))];
        }
        return (slots.Sum(s => s.Best.Marks), slots.SelectMany(s => s.Best.Counted));
    }

    public static string DescribeRule(int? attemptCount, IReadOnlyCollection<Question> siblings)
    {
        var slots = CountSlots(siblings);
        return attemptCount is { } n && n < slots ? $"Attempt any {n} out of {slots}" : "Attempt all";
    }

    public static IReadOnlyList<string> FindIssues(PaperVersion version)
    {
        var issues = new List<string>();
        if (version.Parts.Count == 0) issues.Add("Add at least one part.");
        foreach (var part in version.Parts.OrderBy(p => p.SortOrder))
        {
            var roots = Roots(part).ToList();
            if (roots.Count == 0) { issues.Add($"{part.Title}: add at least one question."); continue; }
            foreach (var q in part.Questions.Where(q => q.MaximumMarks <= 0).OrderBy(q => q.SortOrder)) issues.Add($"{part.Title}: question {FullNumber(q)} has no marks.");
            CheckMarks(part.Title, part.MaximumMarks, part.AttemptCount, roots, issues);
        }
        var sum = version.Parts.Sum(p => p.MaximumMarks);
        if (version.Parts.Count > 0 && sum != version.TotalMarks)
            issues.Add($"The parts add up to {sum:0.##} marks, but the paper total is {version.TotalMarks:0.##}.");
        return issues;
    }

    private static void CheckMarks(string where, decimal expected, int? attemptCount, IReadOnlyCollection<Question> siblings, List<string> issues)
    {
        foreach (var duplicate in siblings.GroupBy(q => q.Number, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            issues.Add($"{where}: question number {duplicate.Key} is used more than once.");

        var slots = new List<(decimal Marks, bool Compulsory)>(siblings.Where(q => q.ChoiceGroup is null).Select(q => (q.MaximumMarks, q.IsCompulsory)));
        foreach (var choice in siblings.Where(q => q.ChoiceGroup is not null).GroupBy(q => q.ChoiceGroup))
        {
            if (choice.Count() < 2) issues.Add($"{where}: choice \"{choice.Key}\" needs at least two alternative questions.");
            if (choice.Select(q => q.MaximumMarks).Distinct().Count() > 1) issues.Add($"{where}: the alternatives in choice \"{choice.Key}\" must carry equal marks.");
            slots.Add((choice.First().MaximumMarks, choice.Any(q => q.IsCompulsory)));
        }

        var obtainable = Obtainable(where, attemptCount, slots, issues);
        if (obtainable is { } marks && marks != expected)
            issues.Add($"{where}: the questions to attempt add up to {marks:0.##} marks, but the maximum is {expected:0.##}.");

        foreach (var q in siblings.Where(q => q.Children.Count > 0).OrderBy(q => q.SortOrder))
            CheckMarks($"{where}, question {FullNumber(q)}", q.MaximumMarks, q.AttemptCount, [.. q.Children], issues);
    }

    private static decimal? Obtainable(string where, int? attemptCount, List<(decimal Marks, bool Compulsory)> slots, List<string> issues)
    {
        if (attemptCount is not { } attempt || attempt == slots.Count) return slots.Sum(s => s.Marks);
        if (attempt > slots.Count)
        {
            issues.Add($"{where}: candidates must attempt {attempt}, but there are only {slots.Count} questions.");
            return null;
        }
        var compulsory = slots.Where(s => s.Compulsory).ToList();
        if (compulsory.Count > attempt)
        {
            issues.Add($"{where}: {compulsory.Count} questions are compulsory, but only {attempt} are to be attempted.");
            return null;
        }
        // With unequal optional questions the maximum would depend on what the candidate picks.
        var optional = slots.Where(s => !s.Compulsory).Select(s => s.Marks).Distinct().ToList();
        if (optional.Count > 1)
        {
            issues.Add($"{where}: questions the candidate can choose between must carry equal marks.");
            return null;
        }
        return compulsory.Sum(s => s.Marks) + (attempt - compulsory.Count) * optional[0];
    }
}
