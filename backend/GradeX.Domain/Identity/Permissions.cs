namespace GradeX.Domain.Identity;

/// <summary>
/// Single source of truth for permission codes. Ids are permanent: append new entries, never renumber.
/// The Angular copy lives in src/app/core/auth/permissions.ts.
/// </summary>
public static class Permissions
{
    public const string DashboardView = "Dashboard.View";
    public const string UsersView = "Users.View";
    public const string UsersCreate = "Users.Create";
    public const string UsersEdit = "Users.Edit";
    public const string UsersChangeStatus = "Users.ChangeStatus";
    public const string UsersResetPassword = "Users.ResetPassword";
    public const string UsersAssignRoles = "Users.AssignRoles";
    public const string UsersResetMfa = "Users.ResetMfa";
    public const string UsersViewActivity = "Users.ViewActivity";
    public const string RolesView = "Roles.View";
    public const string RolesManage = "Roles.Manage";
    public const string RolesManagePermissions = "Roles.ManagePermissions";
    public const string AuditLogsView = "AuditLogs.View";
    public const string ExaminationsView = "Examinations.View";
    public const string ExaminationsManage = "Examinations.Manage";
    public const string CandidatesView = "Candidates.View";
    public const string CandidatesManage = "Candidates.Manage";
    public const string AcademicsView = "Academics.View";
    public const string AcademicsManage = "Academics.Manage";
    public const string PapersView = "Papers.View";
    public const string PapersManage = "Papers.Manage";
    public const string PapersApprove = "Papers.Approve";
    public const string AnswerKeysView = "AnswerKeys.View";
    public const string AnswerKeysManage = "AnswerKeys.Manage";
    public const string AnswerKeysApprove = "AnswerKeys.Approve";
    public const string RubricsView = "Rubrics.View";
    public const string RubricsManage = "Rubrics.Manage";
    public const string RubricsApprove = "Rubrics.Approve";
    public const string ScanningView = "Scanning.View";
    public const string ScanningManage = "Scanning.Manage";
    public const string AnswerBooksResolveExceptions = "AnswerBooks.ResolveExceptions";
    public const string AnswerBooksResolveCritical = "AnswerBooks.ResolveCritical";
    public const string AnswerBooksApprove = "AnswerBooks.Approve";
    public const string BarcodeInventoryManage = "BarcodeInventory.Manage";
    public const string EvaluationsView = "Evaluations.View";
    public const string EvaluationsRun = "Evaluations.Run";
    public const string EvaluationsMark = "Evaluations.Mark";
    public const string EvaluationsConfigure = "Evaluations.Configure";
    public const string EvaluationsApprove = "Evaluations.Approve";
    public const string ResultsView = "Results.View";
    public const string ResultsCompile = "Results.Compile";
    public const string FrontPagesView = "FrontPages.View";
    public const string FrontPagesScan = "FrontPages.Scan";
    public const string UsersManagePermissions = "Users.ManagePermissions";
    public const string UsersDelete = "Users.Delete";
    public const string CheckingView = "Checking.View";
    public const string CheckingUpload = "Checking.Upload";
    public const string CheckingMark = "Checking.Mark";

    /// <summary>
    /// Held by Super Admin alone; no other role or Exam Admin can ever be granted these. The database enforces it too.
    /// Every approval is the Super Admin's (user decision, 2026-12-26), and so is choosing what each Exam Admin may do
    /// (user decision, 2026-12-30).
    /// </summary>
    /// Ids 29 to 31 belonged to examiner assignment, removed with the Examiner role (2026-12-22); ids are never reused.
    public static readonly string[] SuperAdminOnly =
        [UsersCreate, PapersApprove, AnswerKeysApprove, RubricsApprove, AnswerBooksApprove, EvaluationsApprove, UsersManagePermissions, UsersDelete];

    public sealed record Definition(int Id, string Code, string Module, string Name, string Description);

    public static readonly IReadOnlyList<Definition> All =
    [
        new(1, DashboardView, "Dashboard", "View dashboard", "Open the dashboard and its summary figures."),
        new(2, UsersView, "Users", "View users", "Search the user list and open user details."),
        new(3, UsersCreate, "Users", "Create users", "Add new user accounts."),
        new(4, UsersEdit, "Users", "Edit users", "Change names, email addresses and phone numbers."),
        new(5, UsersChangeStatus, "Users", "Activate or deactivate users", "Enable, disable and unlock accounts."),
        new(6, UsersResetPassword, "Users", "Reset passwords", "Issue a temporary password to a user."),
        new(7, UsersAssignRoles, "Users", "Assign roles", "Change which roles a user holds."),
        new(8, UsersResetMfa, "Users", "Reset authenticator", "Remove a user's authenticator so they can enroll again."),
        new(9, UsersViewActivity, "Users", "View user activity", "See the audit trail of an individual user."),
        new(10, RolesView, "Roles", "View roles", "See roles and the permissions they grant."),
        new(11, RolesManage, "Roles", "Create and edit roles", "Add roles and change their name or status."),
        new(12, RolesManagePermissions, "Roles", "Change role permissions", "Grant or remove permissions on a role."),
        new(13, AuditLogsView, "Audit", "View audit log", "Search the full audit trail."),
        new(14, ExaminationsView, "Examinations", "View examinations", "See examinations, their subjects and the date sheet."),
        new(15, ExaminationsManage, "Examinations", "Manage examinations", "Create and edit examinations, subjects, schedule, status and registration."),
        new(16, CandidatesView, "Candidates", "View candidates", "Search candidates, registrations and roll numbers."),
        new(17, CandidatesManage, "Candidates", "Manage candidates", "Edit candidates, import the official roll number list and register candidates."),
        new(18, AcademicsView, "Academic setup", "View academic setup", "See sessions, technologies and subjects."),
        new(19, AcademicsManage, "Academic setup", "Manage academic setup", "Add and edit sessions, technologies and subjects."),
        new(20, PapersView, "Papers", "View papers", "Open question papers, including unreleased ones."),
        new(21, PapersManage, "Papers", "Draft papers", "Create papers, versions, parts and questions."),
        new(22, PapersApprove, "Papers", "Approve papers", "Approve a paper version, which locks it."),
        new(23, AnswerKeysView, "Answer keys", "View answer keys", "Read model answers."),
        new(24, AnswerKeysManage, "Answer keys", "Draft answer keys", "Write and revise answer keys."),
        new(25, AnswerKeysApprove, "Answer keys", "Approve answer keys", "Approve an answer key, which locks it."),
        new(26, RubricsView, "Marking rubrics", "View marking rubrics", "Read marking rules."),
        new(27, RubricsManage, "Marking rubrics", "Draft marking rubrics", "Write and revise marking rules."),
        new(28, RubricsApprove, "Marking rubrics", "Approve marking rubrics", "Approve a rubric for marking and AI evaluation."),
        new(32, ScanningView, "Answer book scanning", "View scanning", "See scanning batches, answer books, their pages and exceptions."),
        new(33, ScanningManage, "Answer book scanning", "Scan answer books", "Create batches, upload scans, correct cover details, enter barcodes and classify pages."),
        new(34, AnswerBooksResolveExceptions, "Answer book scanning", "Resolve exceptions", "Settle warnings on answer books, such as unclear pages or low-confidence values."),
        new(35, AnswerBooksResolveCritical, "Answer book scanning", "Resolve critical exceptions", "Settle candidate, examination, subject, paper and barcode mismatches."),
        new(36, AnswerBooksApprove, "Answer book scanning", "Approve answer books", "Approve or reject verified answer books for evaluation. Never one you worked on."),
        new(37, BarcodeInventoryManage, "Answer book scanning", "Manage barcode inventory", "Import and void the answer-book serial numbers issued for an examination."),
        new(38, EvaluationsView, "Evaluation", "View evaluations", "See AI recommendations, final marks and student reports."),
        new(39, EvaluationsRun, "Evaluation", "Run AI evaluation", "Send answer books for AI evaluation, check which question each answer belongs to, and send them for marking."),
        new(40, EvaluationsMark, "Evaluation", "Physical Examination Control", "Check the AI's marks question by question and change a mark with a reason."),
        new(41, EvaluationsConfigure, "Evaluation", "Configure evaluation", "Set the confidence below which AI results go to a person."),
        new(42, EvaluationsApprove, "Evaluation", "Approve final marks", "Approve the checked marks of a book, which makes them final, or send it back. Never a book one worked on or marked."),
        new(43, ResultsView, "Results", "View results", "See approved subject marks, compiled results and their validation."),
        new(44, ResultsCompile, "Results", "Compile results", "Compile candidate results from approved marks, recompile, validate, export and discard draft batches."),
        new(45, FrontPagesView, "Front page scanning", "View front pages", "See scanned answer-sheet front pages, their images and the details saved from them."),
        new(46, FrontPagesScan, "Front page scanning", "Scan front pages", "Upload a front-page image, correct the details read from it, and confirm and save it."),
        new(47, UsersManagePermissions, "Users", "Choose Exam Admin permissions", "Decide which modules and operations each Exam Admin may use."),
        new(48, UsersDelete, "Users", "Delete users", "Delete an account that has never done any work. Accounts with work can only be deactivated."),
        new(49, CheckingView, "Answer checking", "View answer checking", "See answer books started from a front page, their question paper, pages and marks."),
        new(50, CheckingUpload, "Answer checking", "Upload and send to AI checking", "Start checking from a front page, upload the question paper and the answer pages, and send them to AI checking."),
        new(51, CheckingMark, "Answer checking", "Check AI marks", "Check the AI's marks question by question, change a mark with a reason, and send the marks for approval.")
    ];
}
