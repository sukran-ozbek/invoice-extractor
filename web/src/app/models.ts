/** Mirrors the API's JSON. Dates are ISO strings (YYYY-MM-DD). */
export type DocumentType = 'invoice' | 'receipt' | 'other';

export interface LineItem {
  description: string;
  quantity: number | null;
  unitPrice: number | null;
  amount: number | null;
}

export interface ExtractedDocument {
  documentType: DocumentType;
  vendorName: string | null;
  vendorTaxId: string | null;
  vendorAddress: string | null;
  customerName: string | null;
  documentNumber: string | null;
  issueDate: string | null;
  dueDate: string | null;
  currency: string | null;
  lineItems: LineItem[];
  subtotal: number | null;
  taxRate: number | null;
  taxAmount: number | null;
  total: number | null;
  paymentMethod: string | null;
  confidence: Record<string, number>;
  notes: string[];
}

export type Severity = 'warning' | 'error';

export interface ReviewIssue {
  field: string;
  code: string;
  severity: Severity;
  message: string;
}

export type ReviewStatus = 'ready' | 'needs_review';

export interface ExtractionResponse {
  source: 'demo' | 'claude';
  fileName: string | null;
  document: ExtractedDocument;
  status: ReviewStatus;
  issues: ReviewIssue[];
  remainingToday: number | null;
}

export interface CheckResponse {
  status: ReviewStatus;
  issues: ReviewIssue[];
}

export interface ApiStatus {
  mode: 'demo' | 'live';
  model: string | null;
  maxFileSizeMb: number;
  dailyLimitPerVisitor: number | null;
  remainingToday: number | null;
  supportedTypes: string[];
}

export interface SampleInfo {
  id: string;
  fileName: string;
  mediaType: string;
  title: string;
  description: string;
}

/** A document the reviewer approved, kept in the browser until it is exported. */
export interface ApprovedDocument {
  id: string;
  fileName: string | null;
  approvedAt: string;
  document: ExtractedDocument;
}

/** What is open on the review screen. */
export interface ReviewSession {
  fileName: string | null;
  mediaType: string;
  previewUrl: string;
  source: 'demo' | 'claude';
  document: ExtractedDocument;
  issues: ReviewIssue[];
  status: ReviewStatus;
}
