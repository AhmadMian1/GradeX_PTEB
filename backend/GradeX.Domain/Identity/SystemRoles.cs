namespace GradeX.Domain.Identity;

/// <summary>
/// The roles. Super Admin and Exam Admin are the only staff roles (user decision, 2026-12-22); what an Exam Admin may do
/// comes from the duties a Super Admin gives them (<see cref="Duties"/>). Student is for published results only.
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
        (ExamAdminId, "Exam Admin", "Runs examinations: papers, scanning, AI evaluation and Physical Examination Control, as far as the duties a Super Admin gives allow."),
        (StudentId, "Student", "Views own published results.")
    ];

    public static readonly IReadOnlyDictionary<int, string[]> DefaultPermissions = new Dictionary<int, string[]>
    {
        [SuperAdminId] = [.. Permissions.All.Select(p => p.Code)],
        [ExamAdminId] =
        [
            // Looking only, and never at question papers or who a candidate is: that comes with the duties that need it,
            // so a Physical Examination Control reviewer stays blind to identity. No account management: whoever can
            // reset passwords or assign roles could approve their own work through another account.
            Permissions.DashboardView, Permissions.ExaminationsView, Permissions.AcademicsView, Permissions.EvaluationsView
        ],
        [StudentId] = []
    };
}
