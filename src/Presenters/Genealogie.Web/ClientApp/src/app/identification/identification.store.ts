import { inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { exhaustMap, pipe, switchMap, tap } from 'rxjs';
import { describeError } from '../core/error-messages';
import { IdentificationApi } from './identification-api';

export const IdentificationStore = signalStore(
  withState({
    /** The person the holder says they are, or null. */
    personId: null as string | null,
    /** Whether the answer of the API is known: until then, nothing is offered. */
    loaded: false,
    pending: false,
    error: '',
  }),
  withMethods((store, api = inject(IdentificationApi)) => {
    const start = () => patchState(store, { pending: true, error: '' });
    const fail = (error: unknown) => patchState(store, { pending: false, error: describeError(error) });

    return {
      clearError: () => patchState(store, { error: '' }),
      load: rxMethod<void>(
        pipe(
          switchMap(() => api.read().pipe(tapResponse({
            next: ({ personId }) => patchState(store, { personId, loaded: true }),
            // The tree reads just as well without it.
            error: () => undefined,
          }))),
        ),
      ),
      identify: rxMethod<string>(
        pipe(
          tap(start),
          exhaustMap((personId) => api.identify(personId).pipe(tapResponse({
            next: () => patchState(store, { personId, pending: false }),
            error: fail,
          }))),
        ),
      ),
      withdraw: rxMethod<void>(
        pipe(
          tap(start),
          exhaustMap(() => api.withdraw().pipe(tapResponse({
            next: () => patchState(store, { personId: null, pending: false }),
            error: fail,
          }))),
        ),
      ),
    };
  }),
);
