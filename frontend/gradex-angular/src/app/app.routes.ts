import { Routes } from '@angular/router';
import { authGuard, guestGuard, homeRedirect, mfaGuard, permissionGuard, temporaryPasswordGuard } from './core/auth/guards';
import { Permissions as P } from './core/auth/permissions';
import { AuthLayout } from './layout/auth-layout';
import { MainLayout } from './layout/main-layout';

export const routes: Routes = [
{
  path: '',
  redirectTo: 'login',
  pathMatch: 'full'
},
{
  path: '',
  component: AuthLayout,
  children: [
    { path: 'login', title: 'Sign in', canActivate: [guestGuard], loadComponent: () => import('./features/auth/login').then(m => m.Login) },
    { path: 'login/verify', title: 'Verify sign-in', canActivate: [mfaGuard('verify')], loadComponent: () => import('./features/auth/mfa-verify').then(m => m.MfaVerify) },
    { path: 'login/setup', title: 'Set up authenticator', canActivate: [mfaGuard('enroll')], loadComponent: () => import('./features/auth/mfa-setup').then(m => m.MfaSetup) },
    { path: 'forgot-password', title: 'Forgot password', loadComponent: () => import('./features/auth/forgot-password').then(m => m.ForgotPassword) },
    { path: 'reset-password', title: 'Reset password', loadComponent: () => import('./features/auth/reset-password').then(m => m.ResetPassword) },
    { path: 'change-password', title: 'Choose a new password', canActivate: [temporaryPasswordGuard], loadComponent: () => import('./features/auth/first-password').then(m => m.FirstPassword) },
  ],
},
  {
    path: '', component: MainLayout, canActivate: [authGuard], runGuardsAndResolvers: 'always',
    children: [
      { path: '', pathMatch: 'full', canActivate: [homeRedirect], children: [] },
      { path: 'dashboard', title: 'Dashboard', data: { breadcrumb: 'Dashboard' }, canActivate: [permissionGuard(P.dashboardView)], loadComponent: () => import('./features/dashboard/dashboard').then(m => m.DashboardPage) },
      {
        path: 'checking', data: { breadcrumb: 'Answer checking' }, canActivate: [permissionGuard(P.checkingView, P.evaluationsApprove)],
        children: [
          { path: '', title: 'Answer checking', canActivate: [permissionGuard(P.checkingView)], loadComponent: () => import('./features/checking/checking-list').then(m => m.CheckingList) },
          { path: 'new', title: 'Check an answer book', data: { breadcrumb: 'New' }, canActivate: [permissionGuard(P.checkingUpload)], loadComponent: () => import('./features/checking/checking-workflow').then(m => m.CheckingWorkflow) },
          { path: 'ready', title: 'Ready for AI checking', data: { breadcrumb: 'Ready for AI checking' }, canActivate: [permissionGuard(P.checkingView)], loadComponent: () => import('./features/checking/checking-list').then(m => m.ReadyForAiList) },
          { path: 'approvals', title: 'Approve checked marks', data: { breadcrumb: 'Approvals' }, canActivate: [permissionGuard(P.evaluationsApprove)], loadComponent: () => import('./features/checking/checking-list').then(m => m.CheckingApprovals) },
          { path: 'approvals/:id', title: 'Approve marks', data: { breadcrumb: 'Approve marks' }, canActivate: [permissionGuard(P.evaluationsApprove)], loadComponent: () => import('./features/checking/checking-marks').then(m => m.CheckingMarks) },
          { path: ':id', title: 'Answer book', data: { breadcrumb: 'Answer book' }, canActivate: [permissionGuard(P.checkingView)], loadComponent: () => import('./features/checking/checking-workflow').then(m => m.CheckingWorkflow) },
          { path: ':id/marks', title: 'Check the marks', data: { breadcrumb: 'Marks' }, canActivate: [permissionGuard(P.checkingMark, P.evaluationsApprove)], loadComponent: () => import('./features/checking/checking-marks').then(m => m.CheckingMarks) },
        ],
      },
      {
        path: 'front-pages', data: { breadcrumb: 'Front pages' }, canActivate: [permissionGuard(P.frontPagesView)],
        children: [
          { path: '', title: 'Front pages', loadComponent: () => import('./features/front-pages/front-page-list').then(m => m.FrontPageList) },
          { path: 'scan', title: 'Scan a front page', data: { breadcrumb: 'Scan' }, canActivate: [permissionGuard(P.frontPagesScan)], loadComponent: () => import('./features/front-pages/front-page-scan').then(m => m.FrontPageScan) },
          { path: ':id', title: 'Front page', data: { breadcrumb: 'Front page' }, loadComponent: () => import('./features/front-pages/front-page-review').then(m => m.FrontPageReview) },
        ],
      },
      {
        path: 'examinations', data: { breadcrumb: 'Examinations' }, canActivate: [permissionGuard(P.examinationsView)],
        children: [
          { path: '', title: 'Examinations', loadComponent: () => import('./features/examinations/examination-list').then(m => m.ExaminationList) },
          { path: ':id', title: 'Examination details', data: { breadcrumb: 'Examination details' }, loadComponent: () => import('./features/examinations/examination-detail').then(m => m.ExaminationDetailPage) },
          { path: ':id/register', title: 'Register by roll number', data: { breadcrumb: 'Register by roll number' }, canActivate: [permissionGuard(P.candidatesView)], loadComponent: () => import('./features/examinations/roll-number-registration').then(m => m.RollNumberRegistration) },
          { path: ':id/activation', title: 'Activation', data: { breadcrumb: 'Activation' }, loadComponent: () => import('./features/examinations/activation').then(m => m.ActivationPage) },
          { path: ':id/roll-numbers', title: 'Official roll numbers', data: { breadcrumb: 'Official roll numbers' }, canActivate: [permissionGuard(P.candidatesView)], loadComponent: () => import('./features/examinations/official-roll-numbers').then(m => m.OfficialRollNumbers) },
        ],
      },
      {
        path: 'paper-uploads', data: { breadcrumb: 'Question paper uploads' }, canActivate: [permissionGuard(P.papersView)],
        children: [
          { path: '', title: 'Question paper uploads', loadComponent: () => import('./features/paper-uploads/paper-upload-list').then(m => m.PaperUploadList) },
          { path: ':id', title: 'Review question paper', data: { breadcrumb: 'Review' }, loadComponent: () => import('./features/paper-uploads/paper-upload-review').then(m => m.PaperUploadReview) },
        ],
      },
      {
        path: 'papers', data: { breadcrumb: 'Question papers & answer keys' }, canActivate: [permissionGuard(P.papersView)],
        children: [
          { path: '', title: 'Question papers & answer keys', loadComponent: () => import('./features/papers/paper-list').then(m => m.PaperList) },
          { path: ':id', title: 'Paper details', data: { breadcrumb: 'Paper details' }, loadComponent: () => import('./features/papers/paper-detail').then(m => m.PaperDetailPage) },
        ],
      },
      { path: 'approvals', title: 'Approvals', data: { breadcrumb: 'Approvals' }, canActivate: [permissionGuard(P.papersApprove, P.answerKeysApprove, P.rubricsApprove)], loadComponent: () => import('./features/approvals/approval-list').then(m => m.ApprovalList) },
      {
        path: 'scanning', data: { breadcrumb: 'Scanning' }, canActivate: [permissionGuard(P.scanningView, P.answerBooksApprove, P.barcodeInventoryManage)],
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
          { path: 'dashboard', title: 'Scanning dashboard', data: { breadcrumb: 'Dashboard' }, canActivate: [permissionGuard(P.scanningView)], loadComponent: () => import('./features/scanning/scanning-dashboard').then(m => m.ScanningDashboardPage) },
          {
            path: 'batches', data: { breadcrumb: 'Batches' }, canActivate: [permissionGuard(P.scanningView)],
            children: [
              { path: '', title: 'Scanning batches', loadComponent: () => import('./features/scanning/batch-list').then(m => m.BatchList) },
              { path: ':id', title: 'Batch details', data: { breadcrumb: 'Batch details' }, loadComponent: () => import('./features/scanning/batch-detail').then(m => m.BatchDetailPage) },
            ],
          },
          {
            path: 'answer-books', data: { breadcrumb: 'Answer books' }, canActivate: [permissionGuard(P.scanningView)],
            children: [
              { path: '', title: 'Answer books', loadComponent: () => import('./features/scanning/scanning-lists').then(m => m.AnswerBookList) },
              {
                path: ':id', data: { breadcrumb: 'Answer book' }, loadComponent: () => import('./features/scanning/book-shell').then(m => m.BookShell),
                children: [
                  { path: '', pathMatch: 'full', redirectTo: 'first-page' },
                  { path: 'first-page', title: 'First page scanner', loadComponent: () => import('./features/scanning/first-page').then(m => m.FirstPage) },
                  { path: 'barcode', redirectTo: 'first-page' }, { path: 'cover', redirectTo: 'first-page' },
                  { path: 'overview', title: 'Booklet details', loadComponent: () => import('./features/scanning/book-review').then(m => m.BookOverview) },
                  { path: 'verification', title: 'Record verification', loadComponent: () => import('./features/scanning/book-review').then(m => m.RecordVerification) },
                  { path: 'pages', title: 'Answer pages', loadComponent: () => import('./features/scanning/book-pages').then(m => m.BookPages) },
                  { path: 'approval', title: 'Answer book approval', loadComponent: () => import('./features/scanning/book-approval').then(m => m.BookApproval) },
                  { path: 'evaluation', title: 'AI evaluation', canActivate: [permissionGuard(P.evaluationsView)], loadComponent: () => import('./features/evaluation/evaluation-report').then(m => m.BookEvaluation) },
                  { path: 'history', title: 'Answer book history', loadComponent: () => import('./features/scanning/book-approval').then(m => m.BookHistory) },
                ],
              },
            ],
          },
          {
            path: 'exceptions', data: { breadcrumb: 'Exceptions' }, canActivate: [permissionGuard(P.scanningView)],
            children: [
              { path: '', title: 'Answer book exceptions', loadComponent: () => import('./features/scanning/exceptions').then(m => m.ExceptionList) },
              { path: ':id', title: 'Exception details', data: { breadcrumb: 'Exception' }, loadComponent: () => import('./features/scanning/exceptions').then(m => m.ExceptionDetail) },
            ],
          },
          { path: 'approval', title: 'Answer book approval', data: { breadcrumb: 'Approval' }, canActivate: [permissionGuard(P.answerBooksApprove)], loadComponent: () => import('./features/scanning/book-approval').then(m => m.ApprovalQueue) },
          { path: 'ready', title: 'Ready for AI evaluation', data: { breadcrumb: 'Ready for AI evaluation' }, canActivate: [permissionGuard(P.scanningView)], loadComponent: () => import('./features/scanning/scanning-lists').then(m => m.ReadyList) },
          { path: 'barcodes', title: 'Barcode inventory', data: { breadcrumb: 'Barcode inventory' }, canActivate: [permissionGuard(P.scanningView, P.barcodeInventoryManage)], loadComponent: () => import('./features/scanning/scanning-lists').then(m => m.BarcodeInventoryPage) },
        ],
      },
      {
        path: 'evaluations', data: { breadcrumb: 'AI evaluation' }, canActivate: [permissionGuard(P.evaluationsView)],
        children: [
          { path: '', title: 'AI evaluation', loadComponent: () => import('./features/evaluation/evaluation-list').then(m => m.EvaluationList) },
          { path: ':id', title: 'Evaluation report', data: { breadcrumb: 'Evaluation report' }, loadComponent: () => import('./features/evaluation/evaluation-report').then(m => m.EvaluationReportPage) },
          { path: ':id/answers', title: 'Answers as read', data: { breadcrumb: 'Answers as read' }, loadComponent: () => import('./features/evaluation/answer-mapping').then(m => m.AnswerMappingPage) },
        ],
      },
      {
        path: 'marking', data: { breadcrumb: 'Physical Control approval' }, canActivate: [permissionGuard(P.evaluationsMark)],
        children: [
          { path: '', title: 'Physical Examination Control', loadComponent: () => import('./features/evaluation/marking-list').then(m => m.MarkingList) },
          { path: ':id', title: 'Check answer book', data: { breadcrumb: 'Check answer book' }, loadComponent: () => import('./features/evaluation/marking-screen').then(m => m.MarkingScreen) },
        ],
      },
      {
        path: 'results', data: { breadcrumb: 'Result compilation' }, canActivate: [permissionGuard(P.resultsView)],
        children: [
          { path: '', title: 'Result compilation', loadComponent: () => import('./features/results/result-batch-list').then(m => m.ResultBatchList) },
          { path: 'subject-marks', title: 'Approved subject marks', data: { breadcrumb: 'Approved subject marks' }, loadComponent: () => import('./features/results/subject-marks').then(m => m.SubjectMarks) },
          { path: 'batches/:id', title: 'Result batch', data: { breadcrumb: 'Result batch' }, loadComponent: () => import('./features/results/result-batch-detail').then(m => m.ResultBatchDetail) },
        ],
      },
      {
        path: 'candidates', data: { breadcrumb: 'Candidates' }, canActivate: [permissionGuard(P.candidatesView)],
        children: [
          { path: '', title: 'Candidates', loadComponent: () => import('./features/candidates/candidate-list').then(m => m.CandidateList) },
          { path: ':id', title: 'Candidate details', data: { breadcrumb: 'Candidate details' }, loadComponent: () => import('./features/candidates/candidate-detail').then(m => m.CandidateDetailPage) },
        ],
      },
      { path: 'registrations', title: 'Registrations', data: { breadcrumb: 'Registrations' }, canActivate: [permissionGuard(P.candidatesView)], loadComponent: () => import('./features/candidates/registration-list').then(m => m.RegistrationList) },
      { path: 'sessions', title: 'Academic sessions', data: { breadcrumb: 'Academic sessions' }, canActivate: [permissionGuard(P.academicsView)], loadComponent: () => import('./features/setup/setup-lists').then(m => m.SessionList) },
      { path: 'technologies', title: 'Technologies & trades', data: { breadcrumb: 'Technologies & trades' }, canActivate: [permissionGuard(P.academicsView)], loadComponent: () => import('./features/setup/setup-lists').then(m => m.TechnologyList) },
      { path: 'subjects', title: 'Subjects', data: { breadcrumb: 'Subjects' }, canActivate: [permissionGuard(P.academicsView)], loadComponent: () => import('./features/setup/setup-lists').then(m => m.SubjectList) },
      {
        path: 'users', data: { breadcrumb: 'Users' }, canActivate: [permissionGuard(P.usersView)],
        children: [
          { path: '', title: 'Users', loadComponent: () => import('./features/users/user-list').then(m => m.UserList) },
          { path: ':id', title: 'User details', data: { breadcrumb: 'User details' }, loadComponent: () => import('./features/users/user-detail').then(m => m.UserDetailPage) },
        ],
      },
      {
        path: 'roles', data: { breadcrumb: 'Roles & permissions' }, canActivate: [permissionGuard(P.rolesView)],
        children: [
          { path: '', title: 'Roles & permissions', loadComponent: () => import('./features/roles/role-list').then(m => m.RoleList) },
          { path: ':id', title: 'Role details', data: { breadcrumb: 'Role details' }, loadComponent: () => import('./features/roles/role-detail').then(m => m.RoleDetailPage) },
        ],
      },
      { path: 'audit-logs', title: 'Audit log', data: { breadcrumb: 'Audit log' }, canActivate: [permissionGuard(P.auditLogsView)], loadComponent: () => import('./features/audit/audit-log-list').then(m => m.AuditLogList) },
      { path: 'account', title: 'My account', data: { breadcrumb: 'My account' }, loadComponent: () => import('./features/account/account').then(m => m.AccountPage) },
      { path: 'forbidden', title: 'No access', data: { breadcrumb: 'No access' }, loadComponent: () => import('./features/errors/forbidden').then(m => m.Forbidden) },
      { path: '**', title: 'Page not found', data: { breadcrumb: 'Page not found' }, loadComponent: () => import('./features/errors/not-found').then(m => m.NotFound) },
    ],
  },
];
