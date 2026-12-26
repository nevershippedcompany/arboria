import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { CreatedShareLink, ShareLink, ShareLinksApi } from './share-links-api';
import { ShareLinksStore } from './share-links.store';

const link = (id: string): ShareLink => ({ id, label: `Lien ${id}`, createdAt: '2026-12-21T10:00:00Z' });

class FakeShareLinksApi {
  failure: HttpErrorResponse | null = null;
  readonly revoked: string[] = [];

  list(): Observable<ShareLink[]> {
    return of([link('1')]);
  }

  create(label: string): Observable<CreatedShareLink> {
    return this.answer({ link: { ...link('2'), label }, url: 'https://example.com/shared-tree#2.secret' });
  }

  revoke(id: string): Observable<void> {
    this.revoked.push(id);
    return this.answer(undefined);
  }

  private answer<T>(value: T): Observable<T> {
    return this.failure ? throwError(() => this.failure) : of(value);
  }
}

describe('ShareLinksStore', () => {
  let api: FakeShareLinksApi;

  function createStore() {
    TestBed.configureTestingModule({ providers: [ShareLinksStore, { provide: ShareLinksApi, useValue: api }] });
    return TestBed.inject(ShareLinksStore);
  }

  beforeEach(() => (api = new FakeShareLinksApi()));

  it('adds a new link to the ones in use and shows its address', () => {
    const store = createStore();

    store.create('Cousins');

    expect(store.links()?.map(({ label }) => label)).toEqual(['Lien 1', 'Cousins']);
    expect(store.created()?.url).toContain('#2.secret');
  });

  it('forgets a withdrawn link and its address', () => {
    const store = createStore();
    store.create('Cousins');

    store.revoke('2');

    expect(api.revoked).toEqual(['2']);
    expect(store.links()).toEqual([link('1')]);
    expect(store.created()).toBeNull();
  });

  it('keeps a link that could not be withdrawn and says why', () => {
    const store = createStore();
    api.failure = new HttpErrorResponse({ status: 403 });

    store.revoke('1');

    expect(store.links()).toEqual([link('1')]);
    expect(store.error()).toContain("n'a pas le droit");
    expect(store.pending()).toBe(false);
  });
});
