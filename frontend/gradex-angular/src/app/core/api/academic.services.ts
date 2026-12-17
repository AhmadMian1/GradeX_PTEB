import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Query, local, toParams } from './api.services';
import {
  AcademicOptions, AcademicSession, AllocatedBook, Assignment, AssignmentDetail, AssignmentStatus, BulkRegistrationResult, CandidateDetail, CandidateListItem, DocumentHistory,
  ExaminationDetail, ExaminationListItem, ExaminationOption, ExaminationStatus, ExaminerOption, ImportResult, MarkingDocument, OfficialRollNumber, PaperDetail,
  PaperListItem, PaperVersion, PendingApproval, RegistrationListItem, ScheduleItem, Subject, Technology, VersionSummary,
} from './academic.models';
import { PagedResult } from './models';

/** Form values; the server validates them and the form dialog shows its messages. */
export type Body = Record<string, unknown>;
interface Created { id: number; }

abstract class Api {
  protected readonly http = inject(HttpClient);
  protected read = <T>(url: string, query: Query = {}) => this.http.get<T>(url, { params: toParams(query), context: local() });
  /** For forms, which show errors themselves. */
  protected save = (url: string, id: number | null | undefined, body: Body) =>
    id ? this.http.put<Created | null>(`${url}/${id}`, body, { context: local() }) : this.http.post<Created>(url, body, { context: local() });
}

@Injectable({ providedIn: 'root' })
export class SetupApi extends Api {
  options = () => this.read<AcademicOptions>('/api/academics/options');
  sessions = (q: Query) => this.read<PagedResult<AcademicSession>>('/api/sessions', q);
  technologies = (q: Query) => this.read<PagedResult<Technology>>('/api/technologies', q);
  subjects = (q: Query) => this.read<PagedResult<Subject>>('/api/subjects', q);
  saveSession = (id: number | undefined, body: Body) => this.save('/api/sessions', id, body);
  saveTechnology = (id: number | undefined, body: Body) => this.save('/api/technologies', id, body);
  saveSubject = (id: number | undefined, body: Body) => this.save('/api/subjects', id, body);
}

@Injectable({ providedIn: 'root' })
export class ExaminationsApi extends Api {
  list = (q: Query) => this.read<PagedResult<ExaminationListItem>>('/api/examinations', q);
  options = () => this.read<ExaminationOption[]>('/api/examinations/options');
  get = (id: number) => this.read<ExaminationDetail>(`/api/examinations/${id}`);
  schedule = (id: number) => this.read<ScheduleItem[]>(`/api/examinations/${id}/schedule`);
  saveExamination = (id: number | undefined, body: Body) => this.save('/api/examinations', id, body);
  setSubjects = (id: number, technologyId: number, subjectIds: unknown) =>
    this.http.put<void>(`/api/examinations/${id}/technologies/${technologyId}`, { subjectIds }, { context: local() });
  setStatus = (id: number, status: ExaminationStatus) => this.http.put<void>(`/api/examinations/${id}/status`, { status });
  setRegistration = (id: number, isOpen: boolean) => this.http.put<void>(`/api/examinations/${id}/registration`, { isOpen });
  officialList = (id: number, q: Query) => this.read<PagedResult<OfficialRollNumber>>(`/api/examinations/${id}/official-roll-numbers`, q);
  importOfficialList = (id: number, file: File) => {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<ImportResult>(`/api/examinations/${id}/official-roll-numbers`, form);
  };
  registerOfficial = (id: number) => this.http.post<BulkRegistrationResult>(`/api/examinations/${id}/register-official`, {});
  removeOfficial = (id: number) => this.http.delete<void>(`/api/official-roll-numbers/${id}`);
}

@Injectable({ providedIn: 'root' })
export class CandidatesApi extends Api {
  list = (q: Query) => this.read<PagedResult<CandidateListItem>>('/api/candidates', q);
  get = (id: number) => this.read<CandidateDetail>(`/api/candidates/${id}`);
  saveCandidate = (id: number | undefined, body: Body) => this.save('/api/candidates', id, body);
  registrations = (q: Query) => this.read<PagedResult<RegistrationListItem>>('/api/registrations', q);
  register = (body: Body) => this.save('/api/registrations', null, body);
  setSubjects = (id: number, body: Body) => this.http.put<void>(`/api/registrations/${id}/subjects`, body, { context: local() });
  cancel = (id: number) => this.http.post<void>(`/api/registrations/${id}/cancel`, {});
}

@Injectable({ providedIn: 'root' })
export class PapersApi extends Api {
  list = (q: Query) => this.read<PagedResult<PaperListItem>>('/api/papers', q);
  get = (id: number) => this.read<PaperDetail>(`/api/papers/${id}`);
  savePaper = (id: number | undefined, body: Body) => this.save('/api/papers', id, body);
  schedule = (id: number, body: Body) => this.http.put<void>(`/api/papers/${id}/schedule`, body, { context: local() });
  version = (id: number) => this.read<PaperVersion>(`/api/paper-versions/${id}`);
  createVersion = (paperId: number) => this.http.post<Created>(`/api/papers/${paperId}/versions`, {});
  updateVersion = (id: number, body: Body) => this.save('/api/paper-versions', id, body);
  addPart = (versionId: number, body: Body) => this.save(`/api/paper-versions/${versionId}/parts`, null, body);
  updatePart = (id: number, body: Body) => this.save('/api/paper-parts', id, body);
  deletePart = (id: number) => this.http.delete<void>(`/api/paper-parts/${id}`);
  addQuestion = (partId: number, body: Body) => this.save(`/api/paper-parts/${partId}/questions`, null, body);
  updateQuestion = (id: number, body: Body) => this.save('/api/questions', id, body);
  deleteQuestion = (id: number) => this.http.delete<void>(`/api/questions/${id}`);
}

/** Answer keys and rubrics have the same life cycle, so they share one client. */
export type MarkingKind = 'answer-keys' | 'rubrics';

@Injectable({ providedIn: 'root' })
export class MarkingApi extends Api {
  versions = (kind: MarkingKind, paperVersionId: number) => this.read<VersionSummary[]>(`/api/paper-versions/${paperVersionId}/${kind}`);
  get = (kind: MarkingKind, id: number) => this.read<MarkingDocument>(`/api/${kind}/${id}`);
  create = (kind: MarkingKind, paperVersionId: number) => this.http.post<Created>(`/api/paper-versions/${paperVersionId}/${kind}`, {});
  saveRow = (kind: MarkingKind, id: number, questionId: number, body: Body) =>
    this.http.put<void>(`/api/${kind}/${id}/questions/${questionId}`, body, { context: local() });
}

export type DocumentPath = 'paper-versions' | MarkingKind;

/** Submission and review work the same way for papers, answer keys and rubrics. */
@Injectable({ providedIn: 'root' })
export class ApprovalsApi extends Api {
  pending = (q: Query) => this.read<PagedResult<PendingApproval>>('/api/approvals', q);
  history = (path: DocumentPath, id: number) => this.read<DocumentHistory>(`/api/${path}/${id}/history`);
  move = (path: DocumentPath, id: number, step: 'submit' | 'withdraw' | 'approve', rowVersion: string) =>
    this.http.post<void>(`/api/${path}/${id}/${step}`, { rowVersion });
  reject = (path: DocumentPath, id: number, rowVersion: string, reason: string) =>
    this.http.post<void>(`/api/${path}/${id}/reject`, { rowVersion, reason }, { context: local() });
}

@Injectable({ providedIn: 'root' })
export class AssignmentsApi extends Api {
  list = (q: Query) => this.read<PagedResult<Assignment>>('/api/assignments', q);
  mine = (q: Query) => this.read<PagedResult<Assignment>>('/api/assignments/mine', q);
  get = (id: number) => this.read<AssignmentDetail>(`/api/assignments/${id}`);
  books = (id: number, q: Query) => this.read<PagedResult<AllocatedBook>>(`/api/assignments/${id}/books`, q);
  examiners = () => this.read<ExaminerOption[]>('/api/assignments/examiners');
  papers = (examinationId: number) => this.read<{ paperId: number; name: string }[]>('/api/assignments/papers', { examinationId });
  saveAssignment = (id: number | undefined, body: Body) => this.save('/api/assignments', id, body);
  setStatus = (id: number, status: AssignmentStatus) => this.http.put<void>(`/api/assignments/${id}/status`, { status });
  allocate = (id: number, body: Body) => this.http.post<{ count: number }>(`/api/assignments/${id}/books`, body, { context: local() });
  release = (id: number) => this.http.delete<{ count: number }>(`/api/assignments/${id}/books`);
}
