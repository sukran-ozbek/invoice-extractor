import { Injectable, computed, signal } from '@angular/core';

import { ApprovedDocument, ExtractedDocument } from './models';

const STORAGE_KEY = 'ledgerlens.batch.v1';

/**
 * The approved documents waiting to be exported. They live in this browser only
 * (localStorage), so nothing about the user's invoices is kept on the server.
 */
@Injectable({ providedIn: 'root' })
export class BatchStore {
  private readonly items = signal<ApprovedDocument[]>(load());

  readonly documents = this.items.asReadonly();
  readonly count = computed(() => this.items().length);

  /** Totals per currency, so mixed currencies are never added together. */
  readonly totals = computed(() => {
    const sums = new Map<string, number>();
    for (const { document } of this.items()) {
      if (document.total == null) continue;
      const key = document.currency ?? '—';
      sums.set(key, Math.round(((sums.get(key) ?? 0) + document.total) * 100) / 100);
    }
    return [...sums.entries()].map(([currency, total]) => ({ currency, total }));
  });

  add(fileName: string | null, document: ExtractedDocument): ApprovedDocument {
    const item: ApprovedDocument = {
      id: crypto.randomUUID(),
      fileName,
      approvedAt: new Date().toISOString(),
      document,
    };
    this.update([...this.items(), item]);
    return item;
  }

  remove(id: string): void {
    this.update(this.items().filter((i) => i.id !== id));
  }

  clear(): void {
    this.update([]);
  }

  /** An approved document that looks like the same bill: same vendor and number, or same vendor, date and total. */
  findDuplicate(doc: ExtractedDocument): ApprovedDocument | undefined {
    const vendor = normalize(doc.vendorName);
    if (!vendor) return undefined;
    return this.items().find(({ document: other }) => {
      if (normalize(other.vendorName) !== vendor) return false;
      if (doc.documentNumber && other.documentNumber) {
        return normalize(doc.documentNumber) === normalize(other.documentNumber);
      }
      return doc.issueDate === other.issueDate && doc.total === other.total && doc.total != null;
    });
  }

  private update(items: ApprovedDocument[]): void {
    this.items.set(items);
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(items));
    } catch {
      // Storage full or disabled: the batch still works for this visit.
    }
  }
}

function normalize(value: string | null): string {
  return (value ?? '').trim().toLowerCase().replace(/\s+/g, ' ');
}

function load(): ApprovedDocument[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    const parsed: unknown = raw ? JSON.parse(raw) : [];
    return Array.isArray(parsed) ? (parsed as ApprovedDocument[]) : [];
  } catch {
    return [];
  }
}
