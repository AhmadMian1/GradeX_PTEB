import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Query, local, toParams } from './api.services';
import {
  ApprovalQueueItem, CheckedMarkInput, CheckingPaper, CheckingQuestionInput, Submission, SubmissionListItem, SubmissionMarking,
} from './checking.models';
import { FrontPage, FrontPageFieldInput } from './front-page.models';
import { PagedResult } from './models';

/** The three-step checking flow. Front pages and question papers are read on the GradeX server; only inside pages and questions go to the AI. */
@Injectable({ providedIn: 'root' })
export class CheckingApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/workflow';

  uploadFrontPage(file: File) {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<FrontPage>(`${this.base}/front-page`, form, { context: local() });
  }
  confirmFrontPage = (id: number, body: { fields: FrontPageFieldInput[]; sameRollAndSubjectAccepted: boolean; rowVersion: string }) =>
    this.http.post<Submission>(`${this.base}/front-page/${id}/confirm`, body, { context: local() });
  start = (frontPageId: number) => this.http.post<Submission>(`${this.base}/front-page/${frontPageId}/start`, {}, { context: local() });
  submissionOf = (frontPageId: number) => this.http.get<Submission>(`${this.base}/front-page/${frontPageId}/submission`, { context: local() });

  findPaper = (subjectCode: string, examinationName: string | null) =>
    this.http.get<CheckingPaper | null>(`${this.base}/question-paper/${encodeURIComponent(subjectCode)}`, { params: toParams({ examinationName }), context: local() });
  uploadPaper(subjectCode: string, examinationName: string | null, file: File, replace: boolean) {
    const form = new FormData();
    form.append('file', file, file.name);
    if (examinationName) form.append('examinationName', examinationName);
    form.append('replace', String(replace));
    return this.http.post<CheckingPaper>(`${this.base}/question-paper/${encodeURIComponent(subjectCode)}`, form, { context: local() });
  }
  paper = (id: number) => this.http.get<CheckingPaper>(`${this.base}/question-papers/${id}`, { context: local() });
  paperFile = (id: number) => this.http.get(`${this.base}/question-papers/${id}/file`, { responseType: 'blob', context: local() });
  confirmPaper = (id: number, body: { questions: CheckingQuestionInput[]; instructions: string | null; rowVersion: string }) =>
    this.http.post<CheckingPaper>(`${this.base}/question-papers/${id}/confirm`, body, { context: local() });

  addPages(id: number, files: File[]) {
    const form = new FormData();
    for (const file of files) form.append('files', file, file.name);
    return this.http.post<Submission>(`${this.base}/answer-pages/${id}`, form, { context: local() });
  }
  list = (q: Query) => this.http.get<PagedResult<SubmissionListItem>>(`${this.base}/submissions`, { params: toParams(q), context: local() });
  get = (id: number) => this.http.get<Submission>(`${this.base}/submissions/${id}`, { context: local() });
  pageImage = (id: number, pageId: number, thumbnail = false) =>
    this.http.get(`${this.base}/submissions/${id}/pages/${pageId}/image`, { params: toParams({ thumbnail }), responseType: 'blob', context: local() });
  orderPages = (id: number, pageIds: number[], rowVersion: string) => this.http.put<Submission>(`${this.base}/submissions/${id}/pages/order`, { pageIds, rowVersion }, { context: local() });
  deletePage = (id: number, pageId: number, rowVersion: string) =>
    this.http.post<Submission>(`${this.base}/submissions/${id}/pages/${pageId}/delete`, { rowVersion }, { context: local() });
  send = (id: number, rowVersion: string) => this.http.post<Submission>(`${this.base}/submissions/${id}/send`, { rowVersion }, { context: local() });
  cancel = (id: number, reason: string, rowVersion: string) => this.http.post<void>(`${this.base}/submissions/${id}/cancel`, { reason, rowVersion }, { context: local() });

  marking = (id: number) => this.http.get<SubmissionMarking>(`${this.base}/submissions/${id}/marking`, { context: local() });
  saveMarks = (id: number, marks: CheckedMarkInput[], rowVersion: string) => this.http.put<SubmissionMarking>(`${this.base}/submissions/${id}/marks`, { marks, rowVersion }, { context: local() });
  submit = (id: number, rowVersion: string) => this.http.post<SubmissionMarking>(`${this.base}/submissions/${id}/submit`, { rowVersion }, { context: local() });
  approvals = (q: Query) => this.http.get<PagedResult<ApprovalQueueItem>>(`${this.base}/approvals`, { params: toParams(q), context: local() });
  approve = (id: number, rowVersion: string) => this.http.post<SubmissionMarking>(`${this.base}/submissions/${id}/approve`, { rowVersion }, { context: local() });
  sendBack = (id: number, forReevaluation: boolean, reason: string, rowVersion: string) =>
    this.http.post<SubmissionMarking>(`${this.base}/submissions/${id}/send-back`, { forReevaluation, reason, rowVersion }, { context: local() });
}
