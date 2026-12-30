export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number; }

export interface SignedInUser {
  id: number; username: string; fullName: string; roles: string[]; permissions: string[]; mustChangePassword: boolean;
}
export interface Session { accessToken: string; accessTokenExpiresAt: string; idleTimeoutMinutes: number; user: SignedInUser; }
export interface LoginResult { nextStep: 'verify' | 'enroll'; mfaToken: string; }
export interface MfaEnrollment { qrCodeDataUrl: string; manualKey: string; accountName: string; }
export interface MyAccount {
  username: string; fullName: string; email: string; phoneNumber: string | null; roles: string[];
  lastLoginAt: string | null; passwordChangedAt: string | null; mfaEnabled: boolean; recoveryCodesRemaining: number;
}

export interface RoleRef { id: number; name: string; }
export interface RoleOption extends RoleRef { canAssign: boolean; }
export interface UserListItem {
  id: number; username: string; fullName: string; email: string; isActive: boolean; isLocked: boolean; mfaEnabled: boolean;
  lastLoginAt: string | null; roles: RoleRef[];
}
export interface UserDetail extends UserListItem {
  phoneNumber: string | null; mustChangePassword: boolean; createdAt: string; createdByName: string | null;
  updatedAt: string | null; updatedByName: string | null; rowVersion: string;
}
export interface PermissionChoice { code: string; module: string; name: string; description: string; granted: boolean; alwaysOn: boolean; }
/** applies is false for anyone but an Exam Admin: their role alone decides. */
export interface UserPermissions { applies: boolean; note: string | null; choices: PermissionChoice[]; }
export interface TemporaryPassword { userId: number; username: string; temporaryPassword: string; }

export interface RoleListItem {
  id: number; name: string; description: string | null; isSystem: boolean; isActive: boolean; userCount: number; permissionCount: number;
}
export interface RoleDetail {
  id: number; name: string; description: string | null; isSystem: boolean; isActive: boolean; userCount: number;
  permissions: string[]; rowVersion: string;
}
export interface PermissionInfo { code: string; module: string; name: string; description: string; superAdminOnly: boolean; }

export interface AuditLog {
  id: number; occurredAt: string; action: string; succeeded: boolean; actorName: string | null; targetName: string | null;
  entityType: string | null; entityId: string | null; description: string; details: string | null;
  ipAddress: string | null; userAgent: string | null;
}

/** A null figure is one this user may not see. */
import { FrontPageSummary } from './front-page.models';

export interface Dashboard {
  totalUsers: number | null; activeUsers: number | null; activeExaminations: number | null; totalCandidates: number | null;
  registeredSubjects: number | null; approvedBooks: number | null;
  usersByRole: { role: string; activeUsers: number }[] | null;
  accountSecurity: { lockedAccounts: number; withoutAuthenticator: number; inactiveAccounts: number; failedSignInsLast24Hours: number } | null;
  activitiesAreSystemWide: boolean; recentActivities: AuditLog[];
  /** The three workflow steps; figures are null for a step the person takes no part in. Null when they take part in none. */
  workflow?: WorkflowStep[] | null;
  /** Front-page scanning figures; null when the person may not view front pages. */
  frontPages?: FrontPageSummary | null;
}
export interface WorkflowFigure { label: string; value: number; tone: string; filter: string | null; }
export interface WorkflowStep { number: number; key: string; title: string; description: string; figures: WorkflowFigure[] | null; }
