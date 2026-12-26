import { inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { exhaustMap, pipe, switchMap, tap } from 'rxjs';
import { describeError } from '../core/error-messages';
import { CreatedShareLink, ShareLink, ShareLinksApi } from './share-links-api';

/** The links that open the tree to people without an account. */
export const ShareLinksStore = signalStore(
  withState({
    links: null as ShareLink[] | null,
    /** The link just created: the only moment its address is known. */
    created: null as CreatedShareLink | null,
    pending: false,
    error: '',
  }),
  withMethods((store, api = inject(ShareLinksApi)) => {
    const start = () => patchState(store, { pending: true, error: '' });
    const fail = (error: unknown) => patchState(store, { pending: false, error: describeError(error) });

    return {
      load: rxMethod<void>(
        pipe(
          tap(start),
          switchMap(() => api.list().pipe(tapResponse({
            next: (links) => patchState(store, { links, pending: false }),
            error: fail,
          }))),
        ),
      ),
      create: rxMethod<string>(
        pipe(
          tap(start),
          exhaustMap((label) => api.create(label).pipe(tapResponse({
            next: (created) => patchState(store, ({ links }) => ({ created, links: [...(links ?? []), created.link], pending: false })),
            error: fail,
          }))),
        ),
      ),
      revoke: rxMethod<string>(
        pipe(
          tap(start),
          exhaustMap((id) => api.revoke(id).pipe(tapResponse({
            next: () => patchState(store, ({ links, created }) => ({
              links: (links ?? []).filter((link) => link.id !== id),
              created: created?.link.id === id ? null : created,
              pending: false,
            })),
            error: fail,
          }))),
        ),
      ),
    };
  }),
  withHooks({ onInit: (store) => store.load() }),
);
