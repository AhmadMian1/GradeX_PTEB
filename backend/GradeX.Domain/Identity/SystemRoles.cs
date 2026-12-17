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
        (SuperAdminId, "Super Admin", "Full control of the system, including security settings."),
        (ExamAdminId, "Exam Admin", "Manages examinations and staff accounts."),
        (ScanningOperatorId, "Scanning Operator", "Scans and verifies physical answer books."),
        (ExaminerId, "Examiner", "Evaluates assigned answers and awards marks."),
        (HeadExaminerId, "Head Examiner / Moderator", "Reviews and moderates examiner marks."),
        (StudentId, "Student", "Views own published results.")
    ];

    public static readonly IReadOnlyDictionary<int, string[]> DefaultPermissions = new Dictionary<int, string[]>
    {
        [SuperAdminId] = [.. Permissions.All.Select(p => p.Code)],
        [ExamAdminId] =
        [
            Permissions.DashboardView, Permissions.UsersView, Permissions.UsersEdit,
            Permissions.UsersChangeStatus, Permissions.UsersResetPassword, Permissions.UsersAssignRoles,
            Permissions.UsersViewActivity, Permissions.RolesView,
            Permissions.ExaminationsView, Permissions.ExaminationsManage, Permissions.CandidatesView, Permissions.CandidatesManage,
            Permissions.AcademicsView, Permissions.AcademicsManage, Permissions.PapersView, Permissions.PapersManage,
            Permissions.PapersApprove, Permissions.AnswerKeysView, Permissions.AnswerKeysManage, Permissions.AnswerKeysApprove,
            Permissions.RubricsView, Permissions.RubricsManage, Permissions.RubricsApprove, Permissions.AssignmentsView,
            Permissions.AssignmentsManage
        ],
        [ScanningOperatorId] = [Permissions.DashboardView],
        [ExaminerId] = [Permissions.DashboardView, Permissions.AssignmentsViewOwn],
        [HeadExaminerId] =
        [
            Permissions.DashboardView, Permissions.ExaminationsView, Permissions.AcademicsView, Permissions.PapersView,
            Permissions.AnswerKeysView, Permissions.AnswerKeysManage, Permissions.RubricsView, Permissions.RubricsManage,
            Permissions.AssignmentsView
        ],
        [StudentId] = []
    };
}
