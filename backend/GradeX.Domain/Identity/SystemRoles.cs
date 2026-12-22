namespace GradeX.Domain.Identity;

/// <summary>Initial roles. Ids are fixed; custom roles start at 1000.</summary>
public static class SystemRoles
{
    public const int SuperAdminId = 1;
    public const int ExamAdminId = 2;
    public const int ScanningOperatorId = 3;
    public const int ExaminerId = 4;
    public const int HeadExaminerId = 5;
    public const int StudentId = 6;

    public static readonly IReadOnlyList<(int Id, string Name, string Description)> All =
    [
        (SuperAdminId, "Super Admin", "Manages users, roles and system configuration, with access to every module."),
        (ExamAdminId, "Exam Admin", "Manages examinations, candidates and papers, and approves scanned answer books."),
        (ScanningOperatorId, "Scanning Operator", "Scans answer books, checks what was read and settles warnings."),
        (ExaminerId, "Examiner", "Evaluates assigned answers and awards marks."),
        (HeadExaminerId, "Head Examiner / Moderator", "Approves marking rubrics, and reviews and moderates examiner marks."),
        (StudentId, "Student", "Views own published results.")
    ];

    public static readonly IReadOnlyDictionary<int, string[]> DefaultPermissions = new Dictionary<int, string[]>
    {
        [SuperAdminId] = [.. Permissions.All.Select(p => p.Code)],
        [ExamAdminId] =
        [
            // No account management: whoever can reset passwords or assign roles could approve their own work through another account.
            Permissions.DashboardView,
            Permissions.ExaminationsView, Permissions.ExaminationsManage, Permissions.CandidatesView, Permissions.CandidatesManage,
            Permissions.AcademicsView, Permissions.AcademicsManage, Permissions.PapersView, Permissions.PapersManage,
            Permissions.PapersApprove, Permissions.AnswerKeysView, Permissions.AnswerKeysManage, Permissions.AnswerKeysApprove,
            Permissions.RubricsView, Permissions.RubricsManage, Permissions.RubricsApprove, Permissions.AssignmentsView,
            // Exam Admins check and approve scanned books; operators scan them, so no one approves their own scanning.
            Permissions.ScanningView, Permissions.AnswerBooksResolveExceptions, Permissions.AnswerBooksResolveCritical,
            Permissions.AnswerBooksApprove, Permissions.BarcodeInventoryManage,
            Permissions.EvaluationsView, Permissions.EvaluationsRun
        ],
        [ScanningOperatorId] =
        [
            Permissions.DashboardView, Permissions.ScanningView, Permissions.ScanningManage, Permissions.AnswerBooksResolveExceptions
        ],
        [ExaminerId] = [Permissions.DashboardView, Permissions.AssignmentsViewOwn, Permissions.EvaluationsMark],
        [HeadExaminerId] =
        [
            Permissions.DashboardView, Permissions.ExaminationsView, Permissions.AcademicsView, Permissions.PapersView,
            Permissions.AnswerKeysView, Permissions.AnswerKeysManage, Permissions.RubricsView, Permissions.RubricsManage,
            Permissions.RubricsApprove, Permissions.AssignmentsView, Permissions.EvaluationsView
        ],
        [StudentId] = []
    };
}
