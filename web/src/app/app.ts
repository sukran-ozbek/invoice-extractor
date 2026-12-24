import { Component, OnInit, inject, signal } from '@angular/core';

import { ApiService, ExportFormat } from './api.service';
import { BatchStore } from './batch.store';
import { BatchTable } from './batch-table';
import {
  ApiStatus,
  ExtractedDocument,
  ExtractionResponse,
  ReviewSession,
  SampleInfo,
} from './models';
import { ReviewPanel } from './review-panel';
import { UploadPanel } from './upload-panel';

@Component({
  selector: 'app-root',
  imports: [UploadPanel, ReviewPanel, BatchTable],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  private readonly api = inject(ApiService);
  protected readonly batch = inject(BatchStore);

  protected readonly status = signal<ApiStatus | null>(null);
  protected readonly samples = signal<SampleInfo[]>([]);
  protected readonly session = signal<ReviewSession | null>(null);
  protected readonly busy = signal(false);
  protected readonly exporting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  private objectUrl: string | null = null;

  /** Passed to the review panel so it can warn before a second approval of the same bill. */
  protected readonly duplicateLabel = (doc: ExtractedDocument): string | null => {
    const dup = this.batch.findDuplicate(doc);
    if (!dup) return null;
    return [dup.document.vendorName, dup.document.documentNumber ?? dup.document.issueDate]
      .filter(Boolean)
      .join(', ');
  };

  ngOnInit(): void {
    this.refreshStatus();
    this.api.samples().subscribe({
      next: (s) => this.samples.set(s),
      error: (e: Error) => this.error.set(e.message),
    });
  }

  protected readFile(file: File): void {
    const max = (this.status()?.maxFileSizeMb ?? 5) * 1024 * 1024;
    if (file.size > max) {
      this.error.set(`The file is larger than ${this.status()?.maxFileSizeMb ?? 5} MB.`);
      return;
    }
    this.start();
    this.api.extractFile(file).subscribe({
      next: (response) => {
        this.releasePreview();
        this.objectUrl = URL.createObjectURL(file);
        this.open(response, this.objectUrl, file.type || 'application/octet-stream', file.name);
        this.refreshStatus();
      },
      error: (e: Error) => this.fail(e),
    });
  }

  protected readSample(sample: SampleInfo): void {
    this.start();
    this.api.extractSample(sample.id).subscribe({
      next: (response) => {
        this.releasePreview();
        this.open(response, this.api.sampleFileUrl(sample.id), sample.mediaType, sample.fileName);
      },
      error: (e: Error) => this.fail(e),
    });
  }

  protected approve(document: ExtractedDocument): void {
    const current = this.session();
    this.batch.add(current?.fileName ?? null, document);
    this.notice.set(`${document.vendorName} was added to the list.`);
    this.close();
  }

  protected close(): void {
    this.session.set(null);
    this.releasePreview();
  }

  protected exportBatch(format: ExportFormat): void {
    this.exporting.set(true);
    this.error.set(null);
    this.api.export(this.batch.documents(), format).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `ledgerlens-${new Date().toISOString().slice(0, 10)}.${format}`;
        a.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.exporting.set(false);
      },
      error: (e: Error) => {
        this.error.set(e.message);
        this.exporting.set(false);
      },
    });
  }

  protected clearBatch(): void {
    if (confirm('Remove all approved documents from this list?')) this.batch.clear();
  }

  private open(
    response: ExtractionResponse,
    previewUrl: string,
    mediaType: string,
    fileName: string,
  ): void {
    this.session.set({
      fileName: response.fileName ?? fileName,
      mediaType,
      previewUrl,
      source: response.source,
      document: response.document,
      issues: response.issues,
      status: response.status,
    });
    this.busy.set(false);
  }

  private start(): void {
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);
  }

  private fail(e: Error): void {
    this.busy.set(false);
    this.error.set(e.message);
  }

  private refreshStatus(): void {
    this.api.status().subscribe({ next: (s) => this.status.set(s), error: () => undefined });
  }

  private releasePreview(): void {
    if (this.objectUrl) URL.revokeObjectURL(this.objectUrl);
    this.objectUrl = null;
  }
}
