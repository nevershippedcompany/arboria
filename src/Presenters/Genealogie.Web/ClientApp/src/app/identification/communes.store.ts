import { inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { EMPTY, pipe, switchMap, tap, timer } from 'rxjs';
import { CommunesApi } from './communes-api';
import { Commune } from './identification-api';

/** How long someone stops typing before the directory is asked. */
const PAUSE = 250;

const nothing = { found: [] as Commune[], isMissing: false, isUnavailable: false };

/** The communes proposed for what is being typed. */
export const CommunesStore = signalStore(
  withState(nothing),
  withMethods((store, api = inject(CommunesApi)) => ({
    /** An empty text proposes nothing, and drops the search under way. */
    search: rxMethod<string>(
      pipe(
        tap(() => patchState(store, nothing)),
        switchMap((text) => {
          const isPostalCodeUnfinished = /^\d{1,4}$/.test(text);
          return text.length < 2 || isPostalCodeUnfinished ? EMPTY : timer(PAUSE).pipe(
            switchMap(() => api.search(text)),
            tapResponse({
              next: (found) => patchState(store, { found, isMissing: found.length === 0 }),
              // What was typed is kept all the same.
              error: () => patchState(store, { isUnavailable: true }),
            }),
          );
        }),
      ),
    ),
  })),
);
