import { ExtractedDocument, ExtractionResponse, SampleInfo } from './models';

export function makeDocument(overrides: Partial<ExtractedDocument> = {}): ExtractedDocument {
  return {
    documentType: 'receipt',
    vendorName: 'Northgate Hardware Depot',
    vendorTaxId: null,
    vendorAddress: null,
    customerName: null,
    documentNumber: 'T-58213',
    issueDate: '2026-12-21',
    dueDate: null,
    currency: 'USD',
    lineItems: [{ description: 'Paint roller', quantity: 1, unitPrice: 8.99, amount: 8.99 }],
    subtotal: 8.99,
    taxRate: 7,
    taxAmount: 0.63,
    total: 11.62,
    paymentMethod: 'Cash',
    confidence: { total: 0.62 },
    notes: ['The printed total is 2.00 higher than subtotal plus tax.'],
    ...overrides,
  };
}

export function makeResponse(overrides: Partial<ExtractionResponse> = {}): ExtractionResponse {
  return {
    source: 'demo',
    fileName: 'hardware-receipt.png',
    document: makeDocument(),
    status: 'needs_review',
    issues: [
      {
        field: 'total',
        code: 'total_mismatch',
        severity: 'warning',
        message: 'Subtotal plus tax is 9.62, but the total is 11.62.',
      },
    ],
    remainingToday: null,
    ...overrides,
  };
}

export const SAMPLES: SampleInfo[] = [
  {
    id: 'hardware-receipt',
    fileName: 'hardware-receipt.png',
    mediaType: 'image/png',
    title: 'Hardware store receipt',
    description: 'Tilted photo.',
  },
  {
    id: 'studio-invoice',
    fileName: 'studio-invoice.pdf',
    mediaType: 'application/pdf',
    title: 'Design studio invoice',
    description: 'PDF invoice.',
  },
];
