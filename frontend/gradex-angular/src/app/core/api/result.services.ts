import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Query, local, toParams } from './api.services';
import { PagedResult } from './models';
import {
  ApprovedSubjectMark, CandidateResultDetail, CandidateResultListItem, ResultBatch, ResultBatchListItem, ResultException, SubjectProgress,
} from './result.models';

/** Result compilation and validation (Phase 5). Every result comes from marks a Super Admin approved. */
@Injectable({ providedIn: 'root' })
export class ResultsApi {
  private readonly http = inject(HttpClient);
  approvedMarks = (q: Query) => this.http.get<PagedResult<ApprovedSubjectMark>>('/api/results/approved-subject-marks', { params: toParams(q), context: local() });
  progress = (examinationId: number, technologyId?: number | null) =>
    this.http.get<SubjectProgress[]>(`/api/results/examinations/${examinationId}/subject-progress`, { params: toParams({ technologyId }), context: local() });
  batches = (q: Query) => this.http.get<PagedResult<ResultBatchListItem>>('/api/results/batches', { params: toParams(q), context: local() });
  batch = (id: number) => this.http.get<ResultBatch>(`/api/results/batches/${id}`, { context: local() });
  compile = (body: { examinationId: number; technologyId: number | null }) => this.http.post<{ id: number }>('/api/results/batches', body, { context: local() });
  candidates = (id: number, q: Query) => this.http.get<PagedResult<CandidateResultListItem>>(`/api/results/batches/${id}/candidates`, { params: toParams(q), context: local() });
  candidate = (id: number, candidateResultId: number) => this.http.get<CandidateResultDetail>(`/api/results/batches/${id}/candidates/${candidateResultId}`, { context: local() });
  exceptions = (id: number, q: Query) => this.http.get<PagedResult<ResultException>>(`/api/results/batches/${id}/exceptions`, { params: toParams(q), context: local() });
  recompile = (id: number, rowVersion: string, candidateResultIds: number[] | null = null) =>
    this.http.post<void>(`/api/results/batches/${id}/recompile`, { candidateResultIds, rowVersion }, { context: local() });
  validate = (id: number) => this.http.post<void>(`/api/results/batches/${id}/validate`, {}, { context: local() });
  discard = (id: number, reason: string, rowVersion: string) => this.http.post<void>(`/api/results/batches/${id}/discard`, { reason, rowVersion }, { context: local() });
  export = (id: number) => this.http.get(`/api/results/batches/${id}/export`, { responseType: 'blob', context: local() });
}
