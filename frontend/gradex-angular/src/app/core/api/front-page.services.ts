import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Query, local, toParams } from './api.services';
import { FrontPage, FrontPageFieldInput, FrontPageListItem, FrontPageSummary } from './front-page.models';
import { PagedResult } from './models';

/** Front pages of answer sheets, read locally on the GradeX server and never sent to an outside service. */
@Injectable({ providedIn: 'root' })
export class FrontPagesApi {
  private readonly http = inject(HttpClient);
  list = (q: Query) => this.http.get<PagedResult<FrontPageListItem>>('/api/front-pages', { params: toParams(q), context: local() });
  summary = () => this.http.get<FrontPageSummary>('/api/front-pages/summary', { context: local() });
  get = (id: number) => this.http.get<FrontPage>(`/api/front-pages/${id}`, { context: local() });
  image = (id: number) => this.http.get(`/api/front-pages/${id}/image`, { responseType: 'blob', context: local() });
  upload(file: File) {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<FrontPage>('/api/front-pages', form, { context: local() });
  }
  save = (id: number, body: { fields: FrontPageFieldInput[]; sameRollAndSubjectAccepted: boolean; rowVersion: string }) =>
    this.http.post<FrontPage>(`/api/front-pages/${id}/save`, body, { context: local() });
  cancel = (id: number, reason: string | null, rowVersion: string) =>
    this.http.post<void>(`/api/front-pages/${id}/cancel`, { reason, rowVersion }, { context: local() });
}
