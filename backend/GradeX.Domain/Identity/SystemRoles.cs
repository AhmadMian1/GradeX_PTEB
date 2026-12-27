namespace GradeX.Domain.Identity;

/// <summary>
/// The roles. Super Admin and Exam Admin are the only staff roles (user decision, 2026-12-22). Two-user model (user
/// decision, 2026-12-26): every Exam Admin does all examination work and checking; every approval is the Super Admin's
/// (<see cref="Permissions.SuperAdminOnly"/>). Student is for published results only.
/// Ids 3 to 5 belonged to the removed Scanning Operator, Examiner and Head Examiner roles and are never reused.
/// </summary>
public static class SystemRoles
{
    public const int SuperAdminId = 1;
    public const int ExamAdminId = 2;
    public const int StudentId = 6;

    public static readonly IReadOnlyList<(int Id, string Name, string Description)> All =
    [
        (SuperAdminId, "Super Admin", "Manages users, roles and system configuration, with access to every module."),
        (ExamAdminId, "Exam Admin", "Does all examination work and checking: papers, answer keys, rubrics, scanning, AI evaluation and checking marks. A Super Admin approves."),
        (StudentId, "Student", "Views own published results.")
    ];

    public static readonly IReadOnlyDictionary<int, string[]> DefaultPermissions = new Dictionary<int, string[]>
    {
        [SuperAdminId] = [.. Permissions.All.Select(p => p.Code)],
        [ExamAdminId] =
        [
            // All the work, none of the approvals. No account management: whoever can reset passwords or assign roles
            // could approve their own work through another account.
            Permissions.DashboardView,
            Permissions.ExaminationsView, Permissions.ExaminationsManage,
            Permissions.CandidatesView, Permissions.CandidatesManage,
            Permissions.AcademicsView, Permissions.AcademicsManage,
            Permissions.PapersView, Permissions.PapersManage,
            Permissions.AnswerKeysView, Permissions.AnswerKeysManage,
            Permissions.RubricsView, Permissions.RubricsManage,
            Permissions.ScanningView, Permissions.ScanningManage,
            Permissions.AnswerBooksResolveExceptions, Permissions.AnswerBooksResolveCritical,
            Permissions.BarcodeInventoryManage,
            Permissions.EvaluationsView, Permissions.EvaluationsRun, Permissions.EvaluationsMark,
            Permissions.ResultsView, Permissions.ResultsCompile
        ],
        [StudentId] = []
    };
}
