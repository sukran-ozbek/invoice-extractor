import { Component, input, output, signal } from '@angular/core';

import { ApiStatus, SampleInfo } from './models';

@Component({
  selector: 'app-upload-panel',
  template: `
    <section class="card upload" aria-labelledby="upload-title">
      <h2 id="upload-title">Read a document</h2>
      <label
        class="dropzone"
        [class.dragging]="dragging()"
        [class.disabled]="busy()"
        (dragover)="onDragOver($event)"
        (dragleave)="dragging.set(false)"
        (drop)="onDrop($event)"
      >
        <input
          type="file"
          accept="application/pdf,image/png,image/jpeg,image/webp"
          [disabled]="busy()"
          (change)="onPick($event)"
        />
        <span class="dropzone-title">Drop an invoice or receipt here, or click to choose</span>
        <span class="muted"
          >PDF, PNG, JPEG or WebP, up to {{ status()?.maxFileSizeMb ?? 5 }} MB. Files are read in
          memory and never stored.</span
        >
        @if (status()?.mode === 'demo') {
          <span class="hint">Demo mode: without an AI key only the samples below can be read.</span>
        }
      </label>

      <h3>Or try a sample</h3>
      <ul class="samples">
        @for (sample of samples(); track sample.id) {
          <li>
            <button
              type="button"
              class="sample"
              [disabled]="busy()"
              (click)="sampleChosen.emit(sample)"
            >
              <span class="sample-kind">{{
                sample.mediaType === 'application/pdf' ? 'PDF' : 'Photo'
              }}</span>
              <span class="sample-title">{{ sample.title }}</span>
              <span class="muted">{{ sample.description }}</span>
            </button>
          </li>
        } @empty {
          <li class="muted">Loading samples…</li>
        }
      </ul>
      <p class="muted small">All sample documents are fictional.</p>
    </section>
  `,
})
export class UploadPanel {
  readonly samples = input<SampleInfo[]>([]);
  readonly status = input<ApiStatus | null>(null);
  readonly busy = input(false);

  readonly fileChosen = output<File>();
  readonly sampleChosen = output<SampleInfo>();

  protected readonly dragging = signal(false);

  protected onPick(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) this.fileChosen.emit(file);
    input.value = '';
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    if (!this.busy()) this.dragging.set(true);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file && !this.busy()) this.fileChosen.emit(file);
  }
}
