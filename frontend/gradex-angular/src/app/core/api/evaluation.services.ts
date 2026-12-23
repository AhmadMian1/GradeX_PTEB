import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Query, local, toParams } from './api.services';
import {
  AnswerReading, EvaluationListItem, EvaluationReport, EvaluationService, EvaluationSettings, MarkInput, MarkingBook, MarkingDetail, ReviewAnswerInput,
} from './evaluation.models';
import { PagedResult } from './models';

/** AI evaluation of handed-over answer books, and the report of each. */
@Injectable({ providedIn: 'root' })
export class EvaluationsApi {
  private readonly http = inject(HttpClient);
  list = (q: Query) => this.http.get<PagedResult<EvaluationListItem>>('/api/evaluations', { params: toParams(q), context: local() });
  service = (q: Query = {}) => this.http.get<EvaluationService>('/api/evaluations/service', { params: toParams(q), context: local() });
  settings = () => this.http.get<EvaluationSettings>('/api/evaluations/settings', { context: local() });
  saveSettings = (body: { reliableConfidence: number; autoConfirmMappings: boolean }) => this.http.put<void>('/api/evaluations/settings', body, { context: local() });
  reading = (id: number) => this.http.get<AnswerReading>(`/api/evaluations/${id}/reading`, { context: local() });
  readingPage = (id: number, number: number) => this.http.get(`/api/evaluations/${id}/reading/pages/${number}`, { responseType: 'blob', context: local() });
  review = (id: number, answerId: number, body: ReviewAnswerInput) => this.http.put<void>(`/api/evaluations/${id}/reading/answers/${answerId}`, body, { context: local() });
  sendForMarking = (id: number) => this.http.post<void>(`/api/evaluations/${id}/reading/send`, {}, { context: local() });
  report = (id: number) => this.http.get<EvaluationReport>(`/api/evaluations/${id}/report`, { context: local() });
  runWaiting = () => this.http.post<{ queued: number }>('/api/evaluations/run-waiting', {});
  run = (id: number) => this.http.post<void>(`/api/evaluations/${id}/run`, {});
  /** Accepts what the automated checks found, with a reason, so the book goes to Physical Examination Control. */
  acceptChecks = (id: number, reason: string) => this.http.post<void>(`/api/evaluations/${id}/accept-checks`, { reason }, { context: local() });
}

/** Physical Examination Control: check the AI marks, then approve or reject. Books carry a code only, never the candidate. */
@Injectable({ providedIn: 'root' })
export class MarkingApi {
  private readonly http = inject(HttpClient);
  list = (q: Query) => this.http.get<PagedResult<MarkingBook>>('/api/marking', { params: toParams(q), context: local() });
  get = (id: number) => this.http.get<MarkingDetail>(`/api/marking/${id}`, { context: local() });
  page = (id: number, number: number) => this.http.get(`/api/marking/${id}/pages/${number}`, { responseType: 'blob', context: local() });
  save = (id: number, questionId: number, body: MarkInput) => this.http.put<void>(`/api/marking/${id}/questions/${questionId}`, body, { context: local() });
  approve = (id: number, comment: string | null) => this.http.post<{ totalMarks: number }>(`/api/marking/${id}/approve`, { comment }, { context: local() });
  reject = (id: number, reason: string) => this.http.post<void>(`/api/marking/${id}/reject`, { reason }, { context: local() });
}
