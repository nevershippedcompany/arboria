import { DestroyRef, inject } from '@angular/core';
import { NavigationEnd, Params, Router } from '@angular/router';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';
import { filter } from 'rxjs';

interface PageFiltersState {
  /** The query parameters of each page, by its path, as it was last left. */
  byPage: Record<string, Params>;
}

/**
 * The filters and choices of each page, which live in its query parameters, remembered for the holder to find them back
 * when coming back to the page. Provided by the frame of the pages, it forgets them when the holder signs out.
 */
export const PageFiltersStore = signalStore(
  withState<PageFiltersState>({ byPage: {} }),
  withMethods((store) => ({
    /** The query parameters the page was last left with; none for a page not visited yet. */
    of(path: string): Params {
      return store.byPage()[path] ?? {};
    },

    remember(path: string, queryParams: Params): void {
      patchState(store, { byPage: { ...store.byPage(), [path]: queryParams } });
    },
  })),
  withHooks((store, router = inject(Router), destroyRef = inject(DestroyRef)) => ({
    onInit(): void {
      const subscription = router.events
        .pipe(filter((event) => event instanceof NavigationEnd))
        .subscribe(({ urlAfterRedirects }) => {
          const url = router.parseUrl(urlAfterRedirects);
          const path = `/${url.root.children['primary']?.segments.map(({ path }) => path).join('/') ?? ''}`;
          store.remember(path, url.queryParams);
        });
      destroyRef.onDestroy(() => subscription.unsubscribe());
    },
  })),
);
