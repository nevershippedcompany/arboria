import { inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { exhaustMap, pipe, switchMap, tap } from 'rxjs';
import { describeError } from '../core/error-messages';
import { InvitationsApi, ReceivedInvitation } from './invitations-api';

/** The trees relatives invited the account holder to read. */
export const ReceivedInvitationsStore = signalStore(
  withState({ invitations: null as ReceivedInvitation[] | null, pending: false, error: '' }),
  withMethods((store, api = inject(InvitationsApi)) => {
    const start = () => patchState(store, { pending: true, error: '' });
    const fail = (error: unknown) => patchState(store, { pending: false, error: describeError(error) });

    return {
      load: rxMethod<void>(
        pipe(
          tap(start),
          switchMap(() => api.received().pipe(tapResponse({
            next: (invitations) => patchState(store, { invitations, pending: false }),
            error: fail,
          }))),
        ),
      ),
      accept: rxMethod<string>(
        pipe(
          tap(start),
          exhaustMap((id) => api.accept(id).pipe(tapResponse({
            next: () => patchState(store, ({ invitations }) => ({
              invitations: (invitations ?? []).map((invitation) => (invitation.id === id ? { ...invitation, isAccepted: true } : invitation)),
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
