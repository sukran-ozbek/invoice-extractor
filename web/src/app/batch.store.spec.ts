import { TestBed } from '@angular/core/testing';

import { BatchStore } from './batch.store';
import { makeDocument } from './testing';

describe('BatchStore', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.resetTestingModule();
  });

  const store = () => TestBed.inject(BatchStore);

  it('adds, removes and keeps documents in localStorage', () => {
    const batch = store();
    const item = batch.add('a.png', makeDocument());

    expect(batch.count()).toBe(1);
    expect(JSON.parse(localStorage.getItem('ledgerlens.batch.v1')!)).toHaveLength(1);

    batch.remove(item.id);
    expect(batch.count()).toBe(0);
  });

  it('restores the list on the next visit', () => {
    store().add('a.png', makeDocument());
    TestBed.resetTestingModule();

    expect(TestBed.inject(BatchStore).count()).toBe(1);
  });

  it('sums totals per currency without mixing them', () => {
    const batch = store();
    batch.add(null, makeDocument({ total: 10.1, currency: 'USD' }));
    batch.add(null, makeDocument({ total: 0.2, currency: 'USD' }));
    batch.add(null, makeDocument({ total: 500, currency: 'TRY' }));

    expect(batch.totals()).toEqual([
      { currency: 'USD', total: 10.3 },
      { currency: 'TRY', total: 500 },
    ]);
  });

  it('spots the same bill by vendor and number, ignoring case and spaces', () => {
    const batch = store();
    batch.add(
      null,
      makeDocument({ vendorName: 'Northgate  Hardware Depot', documentNumber: 'T-1' }),
    );

    expect(
      batch.findDuplicate(
        makeDocument({ vendorName: 'northgate hardware depot', documentNumber: 't-1' }),
      ),
    ).toBeDefined();
    expect(batch.findDuplicate(makeDocument({ documentNumber: 'T-2' }))).toBeUndefined();
  });

  it('without numbers, spots the same bill by vendor, date and total', () => {
    const batch = store();
    batch.add(null, makeDocument({ documentNumber: null, issueDate: '2026-12-01', total: 20 }));

    expect(
      batch.findDuplicate(
        makeDocument({ documentNumber: null, issueDate: '2026-12-01', total: 20 }),
      ),
    ).toBeDefined();
    expect(
      batch.findDuplicate(
        makeDocument({ documentNumber: null, issueDate: '2026-12-02', total: 20 }),
      ),
    ).toBeUndefined();
  });

  it('ignores a broken stored value', () => {
    localStorage.setItem('ledgerlens.batch.v1', '{not json');
    expect(store().count()).toBe(0);
  });
});
