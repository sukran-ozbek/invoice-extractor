import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { App } from './app';
import { BatchStore } from './batch.store';
import { SAMPLES, makeResponse } from './testing';

describe('App', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function render() {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    http.expectOne('/api/status').flush({
      mode: 'demo',
      model: null,
      maxFileSizeMb: 5,
      dailyLimitPerVisitor: null,
      remainingToday: null,
      supportedTypes: [],
    });
    http.expectOne('/api/samples').flush(SAMPLES);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  it('shows demo mode and the samples', async () => {
    const { el } = await render();

    expect(el.querySelector('.pill')?.textContent).toContain('Demo mode');
    expect(el.querySelectorAll('.sample')).toHaveLength(2);
  });

  it('opens a sample for review with the problem field highlighted', async () => {
    const { fixture, el } = await render();

    (el.querySelector('.sample') as HTMLButtonElement).click();
    http.expectOne('/api/samples/hardware-receipt/extract').flush(makeResponse());
    await fixture.whenStable();

    expect(el.querySelector('#review-title')?.textContent).toContain('Check the details');
    expect(el.querySelector('.issues')?.textContent).toContain('the total is 11.62');
    expect(el.querySelector('.notes')?.textContent).toContain('2.00 higher');
    const total = el.querySelector('input[name="total"]')!.closest('label')!;
    expect(total.classList).toContain('warning');
    expect(el.querySelector('img')?.getAttribute('src')).toBe('/api/samples/hardware-receipt/file');
  });

  it('approving adds the document to the list', async () => {
    const { fixture, el } = await render();
    (el.querySelector('.sample') as HTMLButtonElement).click();
    http.expectOne('/api/samples/hardware-receipt/extract').flush(makeResponse());
    await fixture.whenStable();

    (el.querySelector('button[type="submit"]') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(TestBed.inject(BatchStore).count()).toBe(1);
    expect(el.querySelector('.batch tbody')?.textContent).toContain('Northgate Hardware Depot');
    expect(el.querySelector('.alert.ok')?.textContent).toContain('was added');
  });

  it('blocks approval while a required field is missing', async () => {
    const { fixture, el } = await render();
    (el.querySelector('.sample') as HTMLButtonElement).click();
    http.expectOne('/api/samples/hardware-receipt/extract').flush(
      makeResponse({
        issues: [
          {
            field: 'vendorName',
            code: 'missing_vendor',
            severity: 'error',
            message: 'The vendor name is missing.',
          },
        ],
      }),
    );
    await fixture.whenStable();

    expect((el.querySelector('button[type="submit"]') as HTMLButtonElement).disabled).toBe(true);
    expect(el.querySelector('input[name="vendorName"]')!.closest('label')!.classList).toContain(
      'error',
    );
  });

  it('shows a friendly error when reading fails', async () => {
    const { fixture, el } = await render();
    (el.querySelector('.sample') as HTMLButtonElement).click();
    http
      .expectOne('/api/samples/hardware-receipt/extract')
      .flush({ error: 'The AI service is busy right now.' }, { status: 503, statusText: 'Busy' });
    await fixture.whenStable();

    expect(el.querySelector('.alert.error')?.textContent).toContain('busy right now');
  });

  it('checks the document again after the reviewer edits a field', async () => {
    const { fixture, el } = await render();
    (el.querySelector('.sample') as HTMLButtonElement).click();
    http.expectOne('/api/samples/hardware-receipt/extract').flush(makeResponse());
    await fixture.whenStable();

    const total = el.querySelector('input[name="total"]') as HTMLInputElement;
    total.value = '9.62';
    total.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, 450));

    const req = http.expectOne('/api/check');
    expect(req.request.body.total).toBe(9.62);
    req.flush({ status: 'ready', issues: [] });
    await fixture.whenStable();

    expect(el.querySelector('.issues')).toBeNull();
    expect(el.querySelector('.badge')?.textContent).toContain('Ready to approve');
  });
});
