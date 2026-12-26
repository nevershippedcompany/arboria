import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { exhaustMap, pipe, tap } from 'rxjs';
import { describeError } from '../core/error-messages';
import { FirstRecord, IdentificationApi } from './identification-api';

/** Starts the tree of a new account holder with their own record, then opens it. */
export const FirstRecordStore = signalStore(
  withState({ pending: false, error: '' }),
  withMethods((store, api = inject(IdentificationApi), router = inject(Router)) => ({
    start: rxMethod<FirstRecord>(
      pipe(
        tap(() => patchState(store, { pending: true, error: '' })),
        exhaustMap((record) => api.startTree(record).pipe(tapResponse({
          next: () => void router.navigateByUrl('/'),
          error: (error) => patchState(store, { pending: false, error: describeError(error) }),
        }))),
      ),
    ),
  })),
);
