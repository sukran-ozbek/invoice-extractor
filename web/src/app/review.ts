import { ExtractedDocument, ReviewIssue, Severity } from './models';

/** Fields with an issue, mapped to the most serious severity, for highlighting inputs. */
export function severityByField(issues: ReviewIssue[]): Map<string, Severity> {
  const map = new Map<string, Severity>();
  for (const issue of issues) {
    if (map.get(issue.field) !== 'error') map.set(issue.field, issue.severity);
  }
  return map;
}

export function hasErrors(issues: ReviewIssue[]): boolean {
  return issues.some((i) => i.severity === 'error');
}

/** A deep copy the review form can edit without touching the original answer. */
export function cloneDocument(doc: ExtractedDocument): ExtractedDocument {
  return structuredClone(doc);
}

/** Quantity × unit price rounded to cents, or null when either is missing. */
export function lineAmount(quantity: number | null, unitPrice: number | null): number | null {
  if (quantity == null || unitPrice == null) return null;
  return Math.round(quantity * unitPrice * 100) / 100;
}

/** Empty strings from cleared inputs become null, so the API sees a missing value. */
export function tidy(doc: ExtractedDocument): ExtractedDocument {
  const text = (v: string | null) => (v == null || v.trim() === '' ? null : v.trim());
  const num = (v: number | null | string) =>
    v === '' || v == null || Number.isNaN(Number(v)) ? null : Number(v);
  return {
    ...doc,
    vendorName: text(doc.vendorName),
    vendorTaxId: text(doc.vendorTaxId),
    vendorAddress: text(doc.vendorAddress),
    customerName: text(doc.customerName),
    documentNumber: text(doc.documentNumber),
    issueDate: text(doc.issueDate),
    dueDate: text(doc.dueDate),
    currency: text(doc.currency)?.toUpperCase() ?? null,
    paymentMethod: text(doc.paymentMethod),
    subtotal: num(doc.subtotal),
    taxRate: num(doc.taxRate),
    taxAmount: num(doc.taxAmount),
    total: num(doc.total),
    lineItems: doc.lineItems.map((l) => ({
      description: l.description?.trim() ?? '',
      quantity: num(l.quantity),
      unitPrice: num(l.unitPrice),
      amount: num(l.amount),
    })),
  };
}

/** Formats an amount for display; currency codes that Intl doesn't know fall back to plain numbers. */
export function formatMoney(value: number | null, currency: string | null): string {
  if (value == null) return '—';
  try {
    if (currency && /^[A-Z]{3}$/.test(currency)) {
      return new Intl.NumberFormat('en-US', { style: 'currency', currency }).format(value);
    }
  } catch {
    // Unknown currency code: fall through.
  }
  return value.toFixed(2) + (currency ? ` ${currency}` : '');
}
