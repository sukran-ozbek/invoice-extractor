import { formatMoney, hasErrors, lineAmount, severityByField, tidy } from './review';
import { makeDocument } from './testing';

describe('review helpers', () => {
  it('keeps the most serious severity per field', () => {
    const map = severityByField([
      { field: 'total', code: 'a', severity: 'warning', message: '' },
      { field: 'total', code: 'b', severity: 'error', message: '' },
      { field: 'total', code: 'c', severity: 'warning', message: '' },
      { field: 'currency', code: 'd', severity: 'warning', message: '' },
    ]);
    expect(map.get('total')).toBe('error');
    expect(map.get('currency')).toBe('warning');
    expect(map.has('vendorName')).toBe(false);
  });

  it('detects blocking errors', () => {
    expect(hasErrors([{ field: 'total', code: 'x', severity: 'warning', message: '' }])).toBe(
      false,
    );
    expect(hasErrors([{ field: 'total', code: 'x', severity: 'error', message: '' }])).toBe(true);
  });

  it('calculates a line amount rounded to cents', () => {
    expect(lineAmount(3, 2.79)).toBe(8.37);
    expect(lineAmount(null, 2)).toBeNull();
  });

  it('turns cleared inputs into nulls and upper-cases the currency', () => {
    const doc = tidy(
      makeDocument({
        vendorName: '  Example  ',
        documentNumber: '',
        currency: 'eur',
        total: '' as unknown as number,
        lineItems: [
          { description: ' Tape ', quantity: '2' as unknown as number, unitPrice: 1.5, amount: 3 },
        ],
      }),
    );
    expect(doc.vendorName).toBe('Example');
    expect(doc.documentNumber).toBeNull();
    expect(doc.currency).toBe('EUR');
    expect(doc.total).toBeNull();
    expect(doc.lineItems[0]).toEqual({
      description: 'Tape',
      quantity: 2,
      unitPrice: 1.5,
      amount: 3,
    });
  });

  it('formats money with the currency, and falls back for unknown codes', () => {
    expect(formatMoney(1234.5, 'USD')).toBe('$1,234.50');
    expect(formatMoney(10, null)).toBe('10.00');
    expect(formatMoney(null, 'USD')).toBe('—');
  });
});
