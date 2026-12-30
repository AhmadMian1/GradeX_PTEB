import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { HANDLES_OWN_ERRORS } from '../http/api-error';
import {
  AuditLog, Dashboard, PagedResult, PermissionInfo, RoleDetail, RoleListItem, RoleOption, TemporaryPassword, UserDetail, UserListItem, UserPermissions,
} from './models';

export type Query = Record<string, string | number | boolean | null | undefined>;

/** Drops empty values, so clearing a filter removes it from the request. */
export function toParams(query: Query): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(query)) if (value !== null && value !== undefined && value !== '') params = params.set(key, value);
  return params;
}

/** For calls whose component shows the error itself, next to the form or table. */
export const local = () => new HttpContext().set(HANDLES_OWN_ERRORS, true);

export interface UserContact { fullName: string; email: string; phoneNumber: string | null; }

@Injectable({ providedIn: 'root' })
export class UsersApi {
  private readonly http = inject(HttpClient);

  list = (query: Query) => this.http.get<PagedResult<UserListItem>>('/api/users', { params: toParams(query), context: local() });
  get = (id: number) => this.http.get<UserDetail>(`/api/users/${id}`, { context: local() });
  activity = (id: number, query: Query) =>
    this.http.get<PagedResult<AuditLog>>(`/api/users/${id}/activity`, { params: toParams(query), context: local() });
  create = (user: UserContact & { username: string; roleIds: number[] }) =>
    this.http.post<TemporaryPassword>('/api/users', user, { context: local() });
  update = (id: number, user: UserContact & { rowVersion: string }) => this.http.put<void>(`/api/users/${id}`, user, { context: local() });
  setRoles = (id: number, roleIds: number[]) => this.http.put<void>(`/api/users/${id}/roles`, { roleIds }, { context: local() });
  setStatus = (id: number, isActive: boolean) => this.http.put<void>(`/api/users/${id}/status`, { isActive });
  unlock = (id: number) => this.http.post<void>(`/api/users/${id}/unlock`, {});
  resetPassword = (id: number) => this.http.post<TemporaryPassword>(`/api/users/${id}/reset-password`, {});
  resetMfa = (id: number) => this.http.post<void>(`/api/users/${id}/reset-mfa`, {});
  permissions = (id: number) => this.http.get<UserPermissions>(`/api/users/${id}/permissions`, { context: local() });
  setPermissions = (id: number, codes: string[]) => this.http.put<void>(`/api/users/${id}/permissions`, { codes }, { context: local() });
  delete = (id: number) => this.http.delete<void>(`/api/users/${id}`, { context: local() });
}

@Injectable({ providedIn: 'root' })
export class RolesApi {
  private readonly http = inject(HttpClient);

  list = (query: Query) => this.http.get<PagedResult<RoleListItem>>('/api/roles', { params: toParams(query), context: local() });
  options = () => this.http.get<RoleOption[]>('/api/roles/options');
  get = (id: number) => this.http.get<RoleDetail>(`/api/roles/${id}`, { context: local() });
  permissions = () => this.http.get<PermissionInfo[]>('/api/permissions', { context: local() });
  create = (role: { name: string; description: string | null }) => this.http.post<{ id: number }>('/api/roles', role, { context: local() });
  update = (id: number, role: { name: string; description: string | null; isActive: boolean; rowVersion: string }) =>
    this.http.put<void>(`/api/roles/${id}`, role, { context: local() });
  setPermissions = (id: number, permissions: string[]) =>
    this.http.put<void>(`/api/roles/${id}/permissions`, { permissions }, { context: local() });
}

@Injectable({ providedIn: 'root' })
export class AuditApi {
  private readonly http = inject(HttpClient);
  list = (query: Query) => this.http.get<PagedResult<AuditLog>>('/api/audit-logs', { params: toParams(query), context: local() });
  actions = () => this.http.get<string[]>('/api/audit-logs/actions');
}

@Injectable({ providedIn: 'root' })
export class DashboardApi {
  private readonly http = inject(HttpClient);
  get = () => this.http.get<Dashboard>('/api/dashboard', { context: local() });
}
