namespace GradeX.Domain.Identity;

/// <summary>
/// A responsibility a Super Admin gives one Exam Admin. Each duty grants a fixed set of permissions on top of the
/// Exam Admin role, which on its own only lets a person look. Separate approval still applies inside a duty:
/// nobody approves their own work.
/// </summary>
public enum Duty { Papers, Scanning, BookApproval, AiEvaluation, PhysicalControl }

public sealed class UserDuty
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public Duty Duty { get; set; }
    public DateTime AssignedAt { get; set; }
    public int? AssignedBy { get; set; }
}

public static class Duties
{
    public sealed record Definition(Duty Duty, string Name, string Description, IReadOnlyList<string> Permissions);

    public static readonly IReadOnlyList<Definition> All =
    [
        new(Duty.Papers, "Examinations, papers, answer keys and rubrics",
            "Upload question papers, set up examinations, candidates and barcode inventories, write answer keys and marking rubrics, and approve those of others.",
            [Permissions.PapersView, Permissions.AnswerKeysView, Permissions.RubricsView, Permissions.CandidatesView, Permissions.ExaminationsManage, Permissions.CandidatesManage, Permissions.AcademicsManage, Permissions.PapersManage, Permissions.PapersApprove,
             Permissions.AnswerKeysManage, Permissions.AnswerKeysApprove, Permissions.RubricsManage, Permissions.RubricsApprove, Permissions.BarcodeInventoryManage]),
        new(Duty.Scanning, "Scanning answer books",
            "Create batches, upload scanned answer books, correct what was read and settle warnings.",
            [Permissions.ScanningView, Permissions.ScanningManage, Permissions.AnswerBooksResolveExceptions]),
        new(Duty.BookApproval, "Answer-book approval",
            "Settle critical exceptions and approve scanned answer books for evaluation. Never a book one worked on.",
            [Permissions.ScanningView, Permissions.CandidatesView, Permissions.AnswerBooksResolveExceptions, Permissions.AnswerBooksResolveCritical, Permissions.AnswerBooksApprove]),
        new(Duty.AiEvaluation, "AI evaluation",
            "Start AI evaluation, check which question each answer belongs to, and correct or accept what the automated checks found.",
            [Permissions.EvaluationsRun]),
        new(Duty.PhysicalControl, "Physical Examination Control approval",
            "Check the AI's marks question by question, change a mark with a reason, and approve or reject the book. Never a book one scanned or evaluated.",
            [Permissions.EvaluationsMark])
    ];

    public static Definition Of(Duty duty) => All.First(d => d.Duty == duty);

    /// <summary>The permissions the duties give. Only an active Exam Admin receives them.</summary>
    public static IEnumerable<string> PermissionsOf(IEnumerable<Duty> duties) => duties.SelectMany(d => Of(d).Permissions).Distinct();
}
