import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PageFiltersStore } from './page-filters.store';

@Component({ template: '' })
class Page {}

describe('PageFiltersStore', () => {
  function createStore() {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'liste', component: Page },
          { path: 'rapport', component: Page },
        ]),
        PageFiltersStore,
      ],
    });
    return { store: TestBed.inject(PageFiltersStore), router: TestBed.inject(Router) };
  }

  it('has no filters for a page not visited yet', () => {
    const { store } = createStore();

    expect(store.of('/liste')).toEqual({});
  });

  it('remembers the filters each page was last left with', async () => {
    const { store, router } = createStore();

    await router.navigateByUrl('/liste?tri=nom&page=2');
    await router.navigateByUrl('/rapport?periode=2026-09');
    await router.navigateByUrl('/liste?tri=date');

    expect(store.of('/liste')).toEqual({ tri: 'date' });
    expect(store.of('/rapport')).toEqual({ periode: '2026-09' });
  });
});
