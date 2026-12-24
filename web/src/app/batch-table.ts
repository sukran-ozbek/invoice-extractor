import { Component, input, output } from '@angular/core';

import { ExportFormat } from './api.service';
import { ApprovedDocument } from './models';
import { formatMoney } from './review';

@Component({
  selector: 'app-batch-table',
  template: `
    <section class="card batch" aria-labelledby="batch-title">
      <header class="batch-head">
        <h2 id="batch-title">Approved documents ({{ documents().length }})</h2>
        <div class="actions">
          <button
            type="button"
            class="secondary"
            [disabled]="!documents().length || exporting()"
            (click)="exportAs.emit('csv')"
          >
            CSV
          </button>
          <button
            type="button"
            class="primary"
            [disabled]="!documents().length || exporting()"
            (click)="exportAs.emit('xlsx')"
          >
            {{ exporting() ? 'Exporting…' : 'Export to Excel' }}
          </button>
        </div>
      </header>

      @if (documents().length) {
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Vendor</th>
                <th>Date</th>
                <th>Document no.</th>
                <th class="num">Total</th>
                <th>File</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (item of documents(); track item.id) {
                <tr>
                  <td>{{ item.document.vendorName }}</td>
                  <td>{{ item.document.issueDate ?? '—' }}</td>
                  <td>{{ item.document.documentNumber ?? '—' }}</td>
                  <td class="num">{{ money(item.document.total, item.document.currency) }}</td>
                  <td class="muted">{{ item.fileName }}</td>
                  <td>
                    <button
                      type="button"
                      class="link danger"
                      (click)="removed.emit(item.id)"
                      [attr.aria-label]="'Remove ' + item.document.vendorName"
                    >
                      Remove
                    </button>
                  </td>
                </tr>
              }
            </tbody>
            <tfoot>
              @for (t of totals(); track t.currency) {
                <tr>
                  <td colspan="3">Total {{ t.currency }}</td>
                  <td class="num">{{ money(t.total, t.currency) }}</td>
                  <td colspan="2"></td>
                </tr>
              }
            </tfoot>
          </table>
        </div>
        <button type="button" class="link danger" (click)="cleared.emit()">Clear the list</button>
      } @else {
        <p class="muted">
          Approved documents appear here. They stay in this browser until you export or clear them.
        </p>
      }
    </section>
  `,
})
export class BatchTable {
  readonly documents = input<ApprovedDocument[]>([]);
  readonly totals = input<{ currency: string; total: number }[]>([]);
  readonly exporting = input(false);

  readonly exportAs = output<ExportFormat>();
  readonly removed = output<string>();
  readonly cleared = output<void>();

  protected money = formatMoney;
}
