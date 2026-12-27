import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Query, local, toParams } from './api.services';
import {
  AcademicOptions, AcademicSession, AnswerKeyFile, AnswerKeyFileDetail, BulkRegistrationResult, CandidateDetail, CandidateListItem, DocumentHistory,
  ExaminationDetail, ExaminationListItem, ExaminationOption, ExaminationOverview, ExaminationStatus, FieldInput, ImportResult, MarkingDocument,
  OfficialRollNumber, PaperDetail, PaperListItem, PaperUpload, PaperUploadHistory, PaperUploadListItem, PaperUploadStatus, PaperVersion, PendingApproval, Readiness,
  RegistrationListItem, RollNumberLookup, ScheduleItem, Subject, Technology, UseSuggestion, VerifiedPaper, VersionSummary,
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
  overview = () => this.read<ExaminationOverview>('/api/examinations/overview');
  readiness = (id: number) => this.read<Readiness>(`/api/examinations/${id}/readiness`);
  lookUpRollNumber = (id: number, rollNumber: string) =>
    this.read<RollNumberLookup>(`/api/examinations/${id}/roll-numbers/${encodeURIComponent(rollNumber)}`);
  registerRollNumber = (id: number, rollNumber: string, examinationSubjectIds: number[] | null) =>
    this.http.post<Created>(`/api/examinations/${id}/roll-numbers/${encodeURIComponent(rollNumber)}/register`, { examinationSubjectIds }, { context: local() });
  schedule = (id: number) => this.read<ScheduleItem[]>(`/api/examinations/${id}/schedule`);
  saveExamination = (id: number | undefined, body: Body) => this.save('/api/examinations', id, body);
  setSubjects = (id: number, technologyId: number, subjectIds: unknown) =>
    this.http.put<void>(`/api/examinations/${id}/technologies/${technologyId}`, { subjectIds }, { context: local() });
  setStatus = (id: number, status: ExaminationStatus) => this.http.put<void>(`/api/examinations/${id}/status`, { status });
  setRegistration = (id: number, isOpen: boolean) => this.http.put<void>(`/api/examinations/${id}/registration`, { isOpen });
  officialList = (id: number, q: Query) => this.read<PagedResult<OfficialRollNumber>>(`/api/examinations/${id}/official-roll-numbers`, q);
  /** Saves nothing when a row is wrong, unless `validOnly` is set. */
  importOfficialList = (id: number, file: File, validOnly = false) => {
    const form = new FormData();
    form.append('file', file);
    form.append('validOnly', String(validOnly));
    return this.http.post<ImportResult>(`/api/examinations/${id}/official-roll-numbers`, form);
  };
  registerOfficial = (id: number, addMissingSubjects = false) =>
    this.http.post<BulkRegistrationResult>(`/api/examinations/${id}/register-official`, {}, { params: toParams({ addMissingSubjects }) });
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
  /** Replaces the parts and questions of a draft with those read from its original. */
  extractQuestions = (id: number, rowVersion: string) => this.http.post<{ questions: number }>(`/api/paper-versions/${id}/extract-questions`, { rowVersion });
  confirmStructure = (id: number, rowVersion: string) => this.http.post<void>(`/api/paper-versions/${id}/confirm-structure`, { rowVersion });
  verifyQuestion = (id: number, rowVersion: string) => this.http.post<void>(`/api/questions/${id}/verify`, { rowVersion });
}

/** Question papers uploaded for reading. Files and page images come back as blobs, because they need the sign-in token. */
@Injectable({ providedIn: 'root' })
export class PaperUploadsApi extends Api {
  list = (q: Query) => this.read<PagedResult<PaperUploadListItem>>('/api/paper-uploads', q);
  get = (id: number) => this.read<PaperUpload>(`/api/paper-uploads/${id}`);
  history = (id: number) => this.read<PaperUploadHistory>(`/api/paper-uploads/${id}/history`);
  page = (id: number, page: number) => this.http.get(`/api/paper-uploads/${id}/pages/${page}`, { responseType: 'blob', context: local() });
  original = (id: number) => this.http.get(`/api/paper-uploads/${id}/original`, { responseType: 'blob' });
  upload = (file: File, paperId: number | null) => {
    const form = new FormData();
    form.append('file', file);
    if (paperId) form.append('paperId', String(paperId));
    return this.http.post<Created>('/api/paper-uploads', form, { context: local() });
  };
  readAgain = (id: number) => this.http.post<void>(`/api/paper-uploads/${id}/read`, {});
  saveFields = (id: number, fields: FieldInput[], rowVersion: string) => this.http.put<void>(`/api/paper-uploads/${id}/fields`, { fields, rowVersion }, { context: local() });
  verify = (id: number, rowVersion: string) => this.http.post<VerifiedPaper>(`/api/paper-uploads/${id}/verify`, { rowVersion }, { context: local() });
  discard = (id: number) => this.http.post<void>(`/api/paper-uploads/${id}/discard`, {});
}

export const UPLOAD_STATUSES: Record<PaperUploadStatus, string> = {
  queued: 'Waiting to be read', processing: 'Reading', needsReview: 'Ready for review', failed: 'Could not be read', verified: 'Saved', discarded: 'Discarded',
};

/** Answer keys and rubrics have the same life cycle, so they share one client. */
export type MarkingKind = 'answer-keys' | 'rubrics';

@Injectable({ providedIn: 'root' })
export class MarkingApi extends Api {
  versions = (kind: MarkingKind, paperVersionId: number) => this.read<VersionSummary[]>(`/api/paper-versions/${paperVersionId}/${kind}`);
  get = (kind: MarkingKind, id: number) => this.read<MarkingDocument>(`/api/${kind}/${id}`);
  create = (kind: MarkingKind, paperVersionId: number) => this.http.post<Created>(`/api/paper-versions/${paperVersionId}/${kind}`, {});
  saveRow = (kind: MarkingKind, id: number, questionId: number, body: Body) =>
    this.http.put<void>(`/api/${kind}/${id}/questions/${questionId}`, body, { context: local() });
  saveInstructions = (id: number, instructions: string | null, rowVersion: string) =>
    this.http.put<void>(`/api/rubrics/${id}/instructions`, { instructions, rowVersion }, { context: local() });
}

/** Files of official answers, uploaded separately from the question paper and read on this server. Nothing reaches the key until a person uses it. */
@Injectable({ providedIn: 'root' })
export class AnswerKeyFilesApi extends Api {
  list = (answerKeyId: number) => this.read<AnswerKeyFile[]>(`/api/answer-keys/${answerKeyId}/files`);
  get = (id: number) => this.read<AnswerKeyFileDetail>(`/api/answer-key-files/${id}`);
  upload = (answerKeyId: number, file: File) => {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<Created>(`/api/answer-keys/${answerKeyId}/files`, form, { context: local() });
  };
  page = (id: number, page: number) => this.http.get(`/api/answer-key-files/${id}/pages/${page}`, { responseType: 'blob', context: local() });
  original = (id: number) => this.http.get(`/api/answer-key-files/${id}/original`, { responseType: 'blob' });
  readAgain = (id: number) => this.http.post<void>(`/api/answer-key-files/${id}/read`, {});
  use = (id: number, answers: UseSuggestion[]) => this.http.post<{ used: number }>(`/api/answer-key-files/${id}/use`, { answers }, { context: local() });
}

export type DocumentPath = 'paper-versions' | MarkingKind;

/** Submission and review work the same way for papers, answer keys and rubrics. */
@Injectable({ providedIn: 'root' })
export class ApprovalsApi extends Api {
  pending = (q: Query) => this.read<PagedResult<PendingApproval>>('/api/approvals', q);
  history = (path: DocumentPath, id: number) => this.read<DocumentHistory>(`/api/${path}/${id}/history`);
  move = (path: DocumentPath, id: number, step: 'submit' | 'withdraw', rowVersion: string) =>
    this.http.post<void>(`/api/${path}/${id}/${step}`, { rowVersion });
  approve = (path: DocumentPath, id: number, rowVersion: string, comment: string | null) =>
    this.http.post<void>(`/api/${path}/${id}/approve`, { rowVersion, comment }, { context: local() });
  reject = (path: DocumentPath, id: number, rowVersion: string, reason: string) =>
    this.http.post<void>(`/api/${path}/${id}/reject`, { rowVersion, reason }, { context: local() });
}

