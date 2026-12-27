import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Body } from './academic.services';
import { Query, local, toParams } from './api.services';
import { PagedResult } from './models';
import {
  AnswerBook, AnswerBookHistory, AnswerPages, AnswerBookListItem, AnswerBookStatus, ApprovalChecklist, Batch, BarcodeImportResult, BarcodeInventoryItem, BarcodeInventorySummary,
  BarcodeValidation, BatchListItem, BatchStatus, BookException, CoverField, CoverFieldInput, ExceptionSummary, InventoryStatus, PageClassification, PageInventory,
  ReadyBook, ScanExaminationOption, ScanningDashboard, UploadResult,
} from './scanning.models';

interface Created { id: number; }

abstract class Api {
  protected readonly http = inject(HttpClient);
  protected read = <T>(url: string, query: Query = {}) => this.http.get<T>(url, { params: toParams(query), context: local() });
  protected image = (url: string) => this.http.get(url, { responseType: 'blob', context: local() });
  /** Sends scans with upload progress events. */
  protected send = (url: string, files: File[]) => {
    const form = new FormData();
    for (const file of files) form.append('files', file, file.name);
    return this.http.post<UploadResult>(url, form, { context: local(), reportProgress: true, observe: 'events' });
  };
}

/** Batches, uploads and the barcode inventory. */
@Injectable({ providedIn: 'root' })
export class ScanningApi extends Api {
  dashboard = (q: Query) => this.read<ScanningDashboard>('/api/scanning/dashboard', q);
  batches = (q: Query) => this.read<PagedResult<BatchListItem>>('/api/scanning/batches', q);
  options = () => this.read<ScanExaminationOption[]>('/api/scanning/batches/options');
  batch = (id: number) => this.read<Batch>(`/api/scanning/batches/${id}`);
  createBatch = (body: Body) => this.http.post<Created>('/api/scanning/batches', body, { context: local() });
  updateBatch = (id: number, body: Body) => this.http.put<void>(`/api/scanning/batches/${id}`, body, { context: local() });
  setBatchStatus = (id: number, status: Exclude<BatchStatus, 'draft'>) =>
    this.http.post<void>(`/api/scanning/batches/${id}/${status === 'open' ? 'open' : 'close'}`, {});
  /** Step 1: every page of every file is the first page of one answer book, which it starts. */
  uploadFirstPages = (batchId: number, files: File[]) => this.send(`/api/scanning/batches/${batchId}/first-pages`, files);
  /** Step 2: answer pages of many books; each page joins the book its barcode names. */
  uploadAnswerPiles = (batchId: number, files: File[]) => this.send(`/api/scanning/batches/${batchId}/answer-piles`, files);
  answerPages = (batchId: number) => this.read<AnswerPages>(`/api/scanning/batches/${batchId}/answer-pages`);
  sortAgain = (batchId: number) => this.http.post<{ placed: number }>(`/api/scanning/batches/${batchId}/sort-again`, {}, { context: local() });
  placePage = (pageId: number, answerBookId: number, reason: string) =>
    this.http.post<void>(`/api/scanning/unmatched-pages/${pageId}/place`, { answerBookId, reason }, { context: local() });
  setPageAside = (pageId: number, reason: string) => this.http.post<void>(`/api/scanning/unmatched-pages/${pageId}/set-aside`, { reason }, { context: local() });

  barcodes = (q: Query) => this.read<PagedResult<BarcodeInventoryItem>>('/api/scanning/barcodes', q);
  /** Issued, used and voided serial numbers of every examination. */
  barcodeSummary = () => this.read<BarcodeInventorySummary[]>('/api/scanning/barcodes/summary');
  importBarcodes = (examinationId: number, file: File) => {
    const form = new FormData();
    form.append('examinationId', String(examinationId));
    form.append('file', file, file.name);
    return this.http.post<BarcodeImportResult>('/api/scanning/barcodes/import', form, { context: local() });
  };
  addBarcodeRange = (body: Body) => this.http.post<BarcodeImportResult>('/api/scanning/barcodes/range', body, { context: local() });
  voidBarcode = (id: number, reason: string) => this.http.post<void>(`/api/scanning/barcodes/${id}/void`, { reason }, { context: local() });
}

/** One answer book: its cover, pages, verification, exceptions and approval. */
@Injectable({ providedIn: 'root' })
export class AnswerBooksApi extends Api {
  list = (q: Query) => this.read<PagedResult<AnswerBookListItem>>('/api/answer-books', q);
  approvalQueue = (q: Query) => this.read<PagedResult<AnswerBookListItem>>('/api/answer-books/approval-queue', q);
  ready = (q: Query) => this.read<PagedResult<ReadyBook>>('/api/answer-books/ready', q);
  handOver = (paperId?: number) => this.http.post<{ moved: number }>('/api/answer-books/ready/hand-over', {}, { params: toParams({ paperId }) });
  get = (id: number) => this.read<AnswerBook>(`/api/answer-books/${id}`);
  pages = (id: number) => this.read<PageInventory>(`/api/answer-books/${id}/pages`);
  history = (id: number) => this.read<AnswerBookHistory>(`/api/answer-books/${id}/history`);
  checklist = (id: number) => this.read<ApprovalChecklist>(`/api/answer-books/${id}/checklist`);
  /** Step 2 for one book: pages added after the pages it already has, in the order given. */
  addAnswerPages = (id: number, files: File[]) => this.send(`/api/answer-books/${id}/answer-pages`, files);
  unmatchedImage = (pageId: number) => this.image(`/api/scanning/unmatched-pages/${pageId}/image`);
  thumbnail = (id: number, pageId: number) => this.image(`/api/answer-books/${id}/pages/${pageId}/thumbnail`);
  pageImage = (id: number, pageId: number) => this.image(`/api/answer-books/${id}/pages/${pageId}/image`);
  coverImage = (id: number, field: CoverField) => this.image(`/api/answer-books/${id}/cover/${field}/image`);
  barcodeImage = (id: number, barcodeId: number) => this.image(`/api/answer-books/${id}/barcodes/${barcodeId}/image`);
  original = (id: number, fileId: number) => this.image(`/api/answer-books/${id}/files/${fileId}/original`);

  reprocess = (id: number) => this.http.post<void>(`/api/answer-books/${id}/reprocess`, {});
  verify = (id: number) => this.http.post<void>(`/api/answer-books/${id}/verify`, {});
  enterBarcode = (id: number, serial: string, reason: string, rowVersion: string) =>
    this.http.put<{ validation: BarcodeValidation }>(`/api/answer-books/${id}/barcode`, { serial, reason, rowVersion }, { context: local() });
  saveCover = (id: number, fields: CoverFieldInput[], reason: string | null, rowVersion: string) =>
    this.http.put<void>(`/api/answer-books/${id}/cover`, { fields, reason, rowVersion }, { context: local() });
  classify = (id: number, pageId: number, classification: PageClassification, reason: string, documentPageNumber: number | null) =>
    this.http.post<void>(`/api/answer-books/${id}/pages/${pageId}/classification`, { classification, reason, documentPageNumber }, { context: local() });
  recordInventory = (id: number, status: InventoryStatus, note: string | null) =>
    this.http.post<void>(`/api/answer-books/${id}/inventory`, { status, note }, { context: local() });
  approve = (id: number, comment: string | null, rowVersion: string) =>
    this.http.post<{ status: AnswerBookStatus }>(`/api/answer-books/${id}/approve`, { comment, rowVersion }, { context: local() });
  reject = (id: number, reason: string, rowVersion: string) => this.http.post<void>(`/api/answer-books/${id}/reject`, { reason, rowVersion }, { context: local() });
  sendBack = (id: number, reason: string, rowVersion: string) => this.http.post<void>(`/api/answer-books/${id}/return`, { reason, rowVersion }, { context: local() });
}

@Injectable({ providedIn: 'root' })
export class BookExceptionsApi extends Api {
  list = (q: Query) => this.read<PagedResult<BookException>>('/api/answer-book-exceptions', q);
  summary = (batchId?: number) => this.read<ExceptionSummary>('/api/answer-book-exceptions/summary', { batchId });
  get = (id: number) => this.read<BookException>(`/api/answer-book-exceptions/${id}`);
  accept = (id: number, reason: string) => this.http.post<void>(`/api/answer-book-exceptions/${id}/accept`, { reason }, { context: local() });
}
