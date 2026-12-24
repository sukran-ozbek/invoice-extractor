import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, throwError } from 'rxjs';

import {
  ApiStatus,
  ApprovedDocument,
  CheckResponse,
  ExtractedDocument,
  ExtractionResponse,
  SampleInfo,
} from './models';

export type ExportFormat = 'xlsx' | 'csv';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  status(): Observable<ApiStatus> {
    return this.http.get<ApiStatus>('/api/status').pipe(catchError(toFriendlyError));
  }

  samples(): Observable<SampleInfo[]> {
    return this.http.get<SampleInfo[]>('/api/samples').pipe(catchError(toFriendlyError));
  }

  sampleFileUrl(id: string): string {
    return `/api/samples/${encodeURIComponent(id)}/file`;
  }

  extractSample(id: string): Observable<ExtractionResponse> {
    return this.http
      .post<ExtractionResponse>(`/api/samples/${encodeURIComponent(id)}/extract`, null)
      .pipe(catchError(toFriendlyError));
  }

  extractFile(file: File): Observable<ExtractionResponse> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http
      .post<ExtractionResponse>('/api/extract', form)
      .pipe(catchError(toFriendlyError));
  }

  check(document: ExtractedDocument): Observable<CheckResponse> {
    return this.http.post<CheckResponse>('/api/check', document).pipe(catchError(toFriendlyError));
  }

  export(documents: ApprovedDocument[], format: ExportFormat): Observable<Blob> {
    const body = {
      documents: documents.map((d) => ({ fileName: d.fileName, document: d.document })),
    };
    return this.http
      .post(`/api/export?format=${format}`, body, { responseType: 'blob' })
      .pipe(catchError(toFriendlyError));
  }
}

/** Turns an HTTP failure into an Error whose message can be shown as is. */
export function toFriendlyError(error: unknown): Observable<never> {
  let message = 'Something went wrong. Please try again.';
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) {
      message = "Can't reach the server. Is the API running?";
    } else if (typeof error.error?.error === 'string') {
      message = error.error.error;
    } else if (error.status === 413) {
      message = 'The file is too large.';
    }
  }
  return throwError(() => new Error(message));
}
