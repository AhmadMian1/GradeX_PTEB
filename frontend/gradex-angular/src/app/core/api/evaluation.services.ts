import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Query, local, toParams } from './api.services';
import { EvaluationListItem, EvaluationReport, EvaluationService, MarkInput, MarkingBook, MarkingDetail } from './evaluation.models';
import { PagedResult } from './models';

/** AI evaluation of handed-over answer books, and the report of each. */
@Injectable({ providedIn: 'root' })
export class EvaluationsApi {
  private readonly http = inject(HttpClient);
  list = (q: Query) => this.http.get<PagedResult<EvaluationListItem>>('/api/evaluations', { params: toParams(q), context: local() });
  service = () => this.http.get<EvaluationService>('/api/evaluations/service', { context: local() });
  report = (id: number) => this.http.get<EvaluationReport>(`/api/evaluations/${id}/report`, { context: local() });
  runWaiting = () => this.http.post<{ queued: number }>('/api/evaluations/run-waiting', {});
  run = (id: number) => this.http.post<void>(`/api/evaluations/${id}/run`, {});
}

/** The signed-in examiner's own books. They carry a code only, never the candidate. */
@Injectable({ providedIn: 'root' })
export class MarkingApi {
  private readonly http = inject(HttpClient);
  list = (q: Query) => this.http.get<PagedResult<MarkingBook>>('/api/marking', { params: toParams(q), context: local() });
  get = (id: number) => this.http.get<MarkingDetail>(`/api/marking/${id}`, { context: local() });
  page = (id: number, number: number) => this.http.get(`/api/marking/${id}/pages/${number}`, { responseType: 'blob', context: local() });
  save = (id: number, questionId: number, body: MarkInput) => this.http.put<void>(`/api/marking/${id}/questions/${questionId}`, body, { context: local() });
  submit = (id: number, comment: string | null) => this.http.post<{ totalMarks: number }>(`/api/marking/${id}/submit`, { comment }, { context: local() });
}
