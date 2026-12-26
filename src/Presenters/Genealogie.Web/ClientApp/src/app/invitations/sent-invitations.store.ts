import { inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { catchError, concat, defer, exhaustMap, ignoreElements, of, pipe, switchMap, tap } from 'rxjs';
import { describeError } from '../core/error-messages';
import { InvitationsApi, SentInvitation } from './invitations-api';

/** The people of their tree an account holder invited to read it. */
export const SentInvitationsStore = signalStore(
  withState({
    invitations: null as SentInvitation[] | null,
    pending: false,
    error: '',
    /** The invitation last emailed. */
    emailedId: '',
    /** Why an invitation, which stands all the same, was not emailed. */
    emailError: '',
  }),
  withMethods((store, api = inject(InvitationsApi)) => {
    const start = () => patchState(store, { pending: true, error: '', emailError: '', emailedId: '' });
    const fail = (error: unknown) => patchState(store, { pending: false, error: describeError(error) });
    const read = () => api.sent().pipe(tapResponse({
      next: (invitations) => patchState(store, { invitations, pending: false }),
      error: fail,
    }));

    const sendEmail = (id: string) => api.sendEmail(id).pipe(
      tap(() => patchState(store, { emailedId: id })),
      catchError((error: unknown) => {
        patchState(store, { emailError: `L’email n’est pas parti. ${describeError(error)}` });
        return of(undefined);
      }),
    );

    return {
      clearError: () => patchState(store, { error: '' }),
      load: rxMethod<void>(pipe(tap(start), switchMap(read))),
      invite: rxMethod<{ personId: string; email: string }>(
        pipe(
          tap(start),
          exhaustMap(({ personId, email }) => api.invite(personId, email).pipe(
            switchMap(({ id }) => concat(sendEmail(id).pipe(ignoreElements()), defer(read))),
            tapResponse({ next: () => undefined, error: fail }),
          )),
        ),
      ),
      sendEmail: rxMethod<string>(
        pipe(tap(start), exhaustMap((id) => sendEmail(id).pipe(tap(() => patchState(store, { pending: false }))))),
      ),
      withdraw: rxMethod<string>(
        pipe(
          tap(start),
          exhaustMap((id) => api.withdraw(id).pipe(tapResponse({
            next: () => patchState(store, ({ invitations }) => ({
              invitations: (invitations ?? []).filter((invitation) => invitation.id !== id), pending: false,
            })),
            error: fail,
          }))),
        ),
      ),
    };
  }),
  withHooks({ onInit: (store) => store.load() }),
);
