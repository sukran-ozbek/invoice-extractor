import {
  Component,
  OnDestroy,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Subject, Subscription, debounceTime, switchMap } from 'rxjs';

import { ApiService } from './api.service';
import { ExtractedDocument, LineItem, ReviewIssue, ReviewSession, Severity } from './models';
import { cloneDocument, hasErrors, lineAmount, severityByField, tidy } from './review';

@Component({
  selector: 'app-review-panel',
  imports: [FormsModule],
  template: `
    @let s = session();
    <section class="card review" aria-labelledby="review-title">
      <header class="review-head">
        <div>
          <h2 id="review-title">Check the details</h2>
          <p class="muted">
            {{ s.fileName }} · read by {{ s.source === 'demo' ? 'demo data' : 'Claude' }}
          </p>
        </div>
        <span class="badge" [class.ok]="issues().length === 0" [class.warn]="issues().length > 0">
          {{ issues().length === 0 ? 'Ready to approve' : issues().length + ' to check' }}
        </span>
      </header>

      <div class="review-grid">
        <div class="preview">
          @if (isPdf()) {
            <iframe [src]="safePreview()" title="Document preview"></iframe>
          } @else {
            <img [src]="s.previewUrl" alt="Uploaded document" />
          }
        </div>

        <form class="fields" (ngSubmit)="approve()" #form="ngForm">
          @if (issues().length > 0) {
            <ul class="issues" aria-live="polite">
              @for (issue of issues(); track $index) {
                <li [class]="issue.severity">{{ issue.message }}</li>
              }
            </ul>
          }
          @if (doc.notes.length > 0) {
            <div class="notes">
              <strong>Notes from the AI</strong>
              <ul>
                @for (note of doc.notes; track $index) {
                  <li>{{ note }}</li>
                }
              </ul>
            </div>
          }

          <div class="row">
            <label [class]="cls('documentType')"
              >Type
              <select
                name="documentType"
                [(ngModel)]="doc.documentType"
                (ngModelChange)="changed()"
              >
                <option value="invoice">Invoice</option>
                <option value="receipt">Receipt</option>
                <option value="other">Other</option>
              </select>
            </label>
            <label [class]="cls('documentNumber')"
              >Document no.
              <input
                name="documentNumber"
                [(ngModel)]="doc.documentNumber"
                (ngModelChange)="changed()"
              />
            </label>
          </div>

          <label [class]="cls('vendorName')"
            >Vendor *
            <input name="vendorName" [(ngModel)]="doc.vendorName" (ngModelChange)="changed()" />
          </label>
          <div class="row">
            <label [class]="cls('vendorTaxId')"
              >Vendor tax ID
              <input name="vendorTaxId" [(ngModel)]="doc.vendorTaxId" (ngModelChange)="changed()" />
            </label>
            <label [class]="cls('customerName')"
              >Customer
              <input
                name="customerName"
                [(ngModel)]="doc.customerName"
                (ngModelChange)="changed()"
              />
            </label>
          </div>

          <div class="row three">
            <label [class]="cls('issueDate')"
              >Date *
              <input
                type="date"
                name="issueDate"
                [(ngModel)]="doc.issueDate"
                (ngModelChange)="changed()"
              />
            </label>
            <label [class]="cls('dueDate')"
              >Due date
              <input
                type="date"
                name="dueDate"
                [(ngModel)]="doc.dueDate"
                (ngModelChange)="changed()"
              />
            </label>
            <label [class]="cls('currency')"
              >Currency
              <input
                name="currency"
                maxlength="3"
                [(ngModel)]="doc.currency"
                (ngModelChange)="changed()"
              />
            </label>
          </div>

          <fieldset class="lines">
            <legend>Line items</legend>
            <table>
              <thead>
                <tr>
                  <th>Description</th>
                  <th>Qty</th>
                  <th>Unit price</th>
                  <th>Amount</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                @for (line of doc.lineItems; track $index; let i = $index) {
                  <tr>
                    <td>
                      <input
                        [name]="'d' + i"
                        aria-label="Description"
                        [(ngModel)]="line.description"
                        (ngModelChange)="changed()"
                      />
                    </td>
                    <td>
                      <input
                        type="number"
                        step="any"
                        [name]="'q' + i"
                        aria-label="Quantity"
                        [(ngModel)]="line.quantity"
                        (ngModelChange)="changed()"
                      />
                    </td>
                    <td>
                      <input
                        type="number"
                        step="any"
                        [name]="'u' + i"
                        aria-label="Unit price"
                        [(ngModel)]="line.unitPrice"
                        (ngModelChange)="changed()"
                      />
                    </td>
                    <td [class]="cls('lineItems[' + i + '].amount')">
                      <input
                        type="number"
                        step="0.01"
                        [name]="'a' + i"
                        aria-label="Amount"
                        [(ngModel)]="line.amount"
                        (ngModelChange)="changed()"
                      />
                    </td>
                    <td class="line-actions">
                      <button
                        type="button"
                        class="link"
                        title="Set amount to quantity × unit price"
                        (click)="recalc(line)"
                      >
                        =
                      </button>
                      <button
                        type="button"
                        class="link danger"
                        title="Remove line"
                        (click)="removeLine(i)"
                      >
                        ×
                      </button>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
            <button type="button" class="link" (click)="addLine()">+ Add line</button>
          </fieldset>

          <div class="row four">
            <label [class]="cls('subtotal')"
              >Subtotal
              <input
                type="number"
                step="0.01"
                name="subtotal"
                [(ngModel)]="doc.subtotal"
                (ngModelChange)="changed()"
              />
            </label>
            <label [class]="cls('taxRate')"
              >Tax rate %
              <input
                type="number"
                step="any"
                name="taxRate"
                [(ngModel)]="doc.taxRate"
                (ngModelChange)="changed()"
              />
            </label>
            <label [class]="cls('taxAmount')"
              >Tax
              <input
                type="number"
                step="0.01"
                name="taxAmount"
                [(ngModel)]="doc.taxAmount"
                (ngModelChange)="changed()"
              />
            </label>
            <label [class]="cls('total')"
              >Total *
              <input
                type="number"
                step="0.01"
                name="total"
                [(ngModel)]="doc.total"
                (ngModelChange)="changed()"
              />
            </label>
          </div>

          @if (duplicateOf(); as dup) {
            <p class="duplicate" role="alert">
              This looks like a document you already approved ({{ dup }}). Approve again only if it
              is a different bill.
            </p>
          }

          <div class="actions">
            <button type="button" class="secondary" (click)="cancelled.emit()">Discard</button>
            <button type="submit" class="primary" [disabled]="blocked()">
              {{ duplicateOf() ? 'Approve anyway' : 'Approve and add to list' }}
            </button>
          </div>
          @if (blocked()) {
            <p class="muted small right">Fill in the fields marked * to approve.</p>
          }
        </form>
      </div>
    </section>
  `,
})
export class ReviewPanel implements OnDestroy {
  private readonly api = inject(ApiService);
  private readonly sanitizer = inject(DomSanitizer);

  readonly session = input.required<ReviewSession>();
  /** Returns a label for an approved document that looks the same, if any. */
  readonly findDuplicate = input<(doc: ExtractedDocument) => string | null>(() => null);

  readonly approved = output<ExtractedDocument>();
  readonly cancelled = output<void>();

  protected doc!: ExtractedDocument;
  protected readonly issues = signal<ReviewIssue[]>([]);
  protected readonly duplicateOf = signal<string | null>(null);

  protected readonly isPdf = computed(() => this.session().mediaType === 'application/pdf');
  protected readonly safePreview = computed<SafeResourceUrl>(() =>
    this.sanitizer.bypassSecurityTrustResourceUrl(this.session().previewUrl),
  );
  private readonly severities = computed(() => severityByField(this.issues()));
  protected readonly blocked = computed(() => hasErrors(this.issues()));

  private readonly edits = new Subject<ExtractedDocument>();
  private readonly subscription: Subscription;

  constructor() {
    effect(() => {
      const s = this.session();
      this.doc = cloneDocument(s.document);
      this.issues.set(s.issues);
      this.duplicateOf.set(this.findDuplicate()(s.document));
    });

    // Re-run the server's checks shortly after the reviewer stops typing.
    this.subscription = this.edits
      .pipe(
        debounceTime(400),
        switchMap((doc) => this.api.check(doc)),
      )
      .subscribe({ next: (result) => this.issues.set(result.issues), error: () => undefined });
  }

  ngOnDestroy(): void {
    this.subscription.unsubscribe();
  }

  protected cls(field: string): string {
    const severity: Severity | undefined = this.severities().get(field);
    return severity ? `field ${severity}` : 'field';
  }

  protected changed(): void {
    const doc = tidy(this.doc);
    this.duplicateOf.set(this.findDuplicate()(doc));
    this.edits.next(doc);
  }

  protected recalc(line: LineItem): void {
    const amount = lineAmount(line.quantity, line.unitPrice);
    if (amount != null) {
      line.amount = amount;
      this.changed();
    }
  }

  protected addLine(): void {
    this.doc.lineItems.push({ description: '', quantity: 1, unitPrice: null, amount: null });
    this.changed();
  }

  protected removeLine(index: number): void {
    this.doc.lineItems.splice(index, 1);
    this.changed();
  }

  protected approve(): void {
    if (!this.blocked()) this.approved.emit(tidy(this.doc));
  }
}
