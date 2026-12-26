import { InjectionToken, inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { exhaustMap, pipe, tap } from 'rxjs';
import { describeError } from '../core/error-messages';
import { OAuthApi } from './oauth-api';
import { AuthorizationRequest } from './oauth.models';

/** Leaves the application for another site, such as the client an authorization is sent back to. */
export const LEAVE_FOR = new InjectionToken<(url: string) => void>('LEAVE_FOR', {
  providedIn: 'root',
  factory: () => (url: string) => window.location.assign(url),
});

interface AuthorizationState {
  pending: boolean;
  error: string | null;
  refused: boolean;
}

/** The answer of the holder to a client asking to act on their accounts. Provided by the authorization page. */
export const AuthorizationStore = signalStore(
  withState<AuthorizationState>({ pending: false, error: null, refused: false }),
  withMethods((store, api = inject(OAuthApi), leaveFor = inject(LEAVE_FOR)) => ({
    /** Agrees to the request, then sends the holder back to the client with the code. */
    authorize: rxMethod<AuthorizationRequest>(
      pipe(
        tap(() => patchState(store, { pending: true, error: null })),
        exhaustMap((request) =>
          api.authorize(request).pipe(
            tapResponse({
              // The page stays pending while the browser leaves it.
              next: ({ redirectUrl }) => leaveFor(redirectUrl),
              error: (error: unknown) => patchState(store, { pending: false, error: describeError(error) }),
            }),
          ),
        ),
      ),
    ),
    /** Nothing is sent to the client: it only learns that no code will come. */
    refuse(): void {
      patchState(store, { refused: true });
    },
  })),
);
