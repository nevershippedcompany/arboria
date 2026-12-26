import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { GenealogyApi, PendingTransfer } from '../../genealogy/genealogy-api';
import { CONVERT_PICTURE } from '../../genealogy/prepare-document';
import { UploadStore } from './upload.store';

const transfer: PendingTransfer = {
  sourceTitle: 'Source Fictive', title: 'Pièce fictive', reference: 'Exemple', expiresAt: '2026-12-21T10:00:00Z', maximumBytes: 10,
};
const refusal = (code: string) => new HttpErrorResponse({ status: 400, error: { code } });

class FakeGenealogyApi {
  failure: HttpErrorResponse | null = null;
  readonly sent: { ticket: string; file: File }[] = [];

  pendingTransfer(): Observable<PendingTransfer> {
    return this.failure ? throwError(() => this.failure) : of(transfer);
  }

  upload(ticket: string, file: File): Observable<{ id: string }> {
    if (this.failure) return throwError(() => this.failure);
    this.sent.push({ ticket, file });
    return of({ id: ticket });
  }
}

describe('UploadStore', () => {
  const pdf = new File(['%PDF'], 'acte.pdf', { type: 'application/pdf' });
  let api: FakeGenealogyApi;

  function createStore() {
    TestBed.configureTestingModule({
      providers: [
        UploadStore,
        { provide: GenealogyApi, useValue: api },
        { provide: CONVERT_PICTURE, useValue: async () => new File(['jpg'], 'photo.jpg', { type: 'image/jpeg' }) },
      ],
    });
    return TestBed.inject(UploadStore);
  }

  beforeEach(() => (api = new FakeGenealogyApi()));

  it('sends the chosen file with its ticket', async () => {
    const store = createStore();
    store.load('ticket-1');
    store.choose(pdf);
    await vi.waitFor(() => expect(store.file()).toBe(pdf));

    store.send('ticket-1');

    expect(api.sent).toEqual([{ ticket: 'ticket-1', file: pdf }]);
    expect(store.sent()).toBe(true);
  });

  it('says when a picture had to be converted', async () => {
    const store = createStore();
    store.load('ticket-1');

    store.choose(new File(['photo'], 'photo.heic', { type: 'image/heic' }));

    await vi.waitFor(() => expect(store.file()?.name).toBe('photo.jpg'));
    expect(store.isConverted()).toBe(true);
  });

  it('refuses a file that is too large before sending it', async () => {
    const store = createStore();
    store.load('ticket-1');

    store.choose(new File(['a very long document'], 'acte.pdf', { type: 'application/pdf' }));

    await vi.waitFor(() => expect(store.error()).toContain('8 Mo'));
    expect(store.file()).toBeNull();
  });

  it('explains that a ticket can no longer be used', () => {
    api.failure = refusal('transfer.missing');
    const store = createStore();

    store.load('ticket-1');

    expect(store.unusable()).toContain('Demandez-en un nouveau');
  });

  it('keeps the file after a refusal so that it can be sent again', async () => {
    const store = createStore();
    store.load('ticket-1');
    store.choose(pdf);
    await vi.waitFor(() => expect(store.file()).toBe(pdf));
    api.failure = refusal('document.invalid_type');

    store.send('ticket-1');

    expect(store.error()).toContain('PDF, JPEG et PNG');
    expect(store.sent()).toBe(false);
    expect(store.file()).toBe(pdf);
  });
});
