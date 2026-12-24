import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';

import { ApiService } from './api.service';
import { makeDocument, makeResponse } from './testing';

describe('ApiService', () => {
  let api: ApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('uploads the file as multipart form data', async () => {
    const file = new File(['%PDF-1.7'], 'bill.pdf', { type: 'application/pdf' });
    const result = firstValueFrom(api.extractFile(file));

    const req = http.expectOne('/api/extract');
    expect(req.request.method).toBe('POST');
    expect((req.request.body as FormData).get('file')).toBeInstanceOf(File);
    req.flush(makeResponse());

    expect((await result).document.vendorName).toBe('Northgate Hardware Depot');
  });

  it("shows the server's error message", async () => {
    const result = firstValueFrom(api.extractSample('x'));
    http
      .expectOne('/api/samples/x/extract')
      .flush({ error: 'Sample not found.' }, { status: 404, statusText: 'Not Found' });

    await expect(result).rejects.toThrow('Sample not found.');
  });

  it('explains when the server cannot be reached', async () => {
    const result = firstValueFrom(api.status());
    http.expectOne('/api/status').error(new ProgressEvent('error'), { status: 0 });

    await expect(result).rejects.toThrow("Can't reach the server");
  });

  it('sends approved documents to the export endpoint and asks for a file', () => {
    api
      .export([{ id: '1', fileName: 'a.png', approvedAt: '', document: makeDocument() }], 'csv')
      .subscribe();

    const req = http.expectOne('/api/export?format=csv');
    expect(req.request.responseType).toBe('blob');
    expect(req.request.body.documents[0].fileName).toBe('a.png');
    req.flush(new Blob(['x']));
  });
});
