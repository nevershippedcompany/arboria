import { InjectionToken, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Observable,
  catchError,
  exhaustMap,
  finalize,
  of,
  pipe,
  shareReplay,
  switchMap,
  tap,
  throwError,
} from 'rxjs';
import { AuthApi } from './auth-api';
import { Registration, Session, Verification } from './auth.models';
import { describeError } from '../core/error-messages';

/** Where the session is kept across page reloads. */
export const SESSION_STORAGE = new InjectionToken<Storage>('SESSION_STORAGE', {
  providedIn: 'root',
  factory: () => localStorage,
});

/** Where a new account holder starts their tree with their own record. */
export const FIRST_RECORD_URL = '/my-record';

const storageKey = 'genealogie.session';

/** How long before its expiry an access token is renewed, so that it does not expire on the way to the API. */
const renewalMargin = 30_000;

// A session kept before sessions had a key cannot be renewed: it counts as none, and the person logs in again.
function storedSession(storage: Storage): Session | null {
  const stored = storage.getItem(storageKey);
  const session = stored ? (JSON.parse(stored) as Session) : null;
  return session?.sessionKey ? session : null;
}

/**
 * The page to open once signed in, if it is one of the application: an address from the query string must never send
 * the person to another site.
 */
export function returnUrl(candidate: string | null | undefined): string {
  return candidate?.startsWith('/') && !candidate.startsWith('//') && !candidate.startsWith('/\\') ? candidate : '/';
}

export type Flow = 'registration' | 'login';

/** A code was emailed and is waiting to be typed back. */
export interface PendingVerification {
  flow: Flow;
  verificationId: string;
  email: string;
}

/** A login code and the login it was sent for, as a link carries them. */
export interface LoginLink {
  email: string;
  verificationId: string;
  code: string;
}

interface AuthState {
  session: Session | null;
  verification: PendingVerification | null;
  pending: boolean;
  error: string | null;
  /** The page to open once signed in, such as the authorization page that asked for a login. */
  returnUrl: string;
}

const initialState: AuthState = { session: null, verification: null, pending: false, error: null, returnUrl: '/' };

/** Registration, login and the session of the account holder. */
export const AuthStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withComputed(({ session }) => ({
    account: computed(() => session()?.account ?? null),
  })),
  withMethods((store, api = inject(AuthApi), storage = inject(SESSION_STORAGE), router = inject(Router)) => {
    const start = () => patchState(store, { pending: true, error: null });
    const fail = (error: unknown) => patchState(store, { pending: false, error: describeError(error) });

    const awaitCode = (flow: Flow, email: string, request: Observable<Verification>) =>
      request.pipe(
        tapResponse({
          next: ({ verificationId }) =>
            patchState(store, { pending: false, verification: { flow, verificationId, email } }),
          error: fail,
        }),
      );

    const saveSession = (session: Session | null) => {
      if (session) {
        storage.setItem(storageKey, JSON.stringify(session));
      } else {
        storage.removeItem(storageKey);
      }
      patchState(store, { session });
    };

    const forget = () => {
      saveSession(null);
      patchState(store, initialState);
      void router.navigate(['/login']);
    };

    let renewal: Observable<Session> | null = null;

    // Requests sent together while the token expires share a single renewal, since a key renews only once.
    const renewSession = (used: Session): Observable<Session> => {
      const current = store.session();
      if (current && current.sessionKey !== used.sessionKey) {
        return of(current);
      }

      renewal ??= api.renewSession(used.sessionKey).pipe(
        catchError((error: unknown) => {
          // Another tab may have renewed the session with the same key first, and kept the next key.
          const stored = storedSession(storage);
          if (stored && stored.sessionKey !== used.sessionKey) {
            return of(stored);
          }
          if (error instanceof HttpErrorResponse && error.status === 401) {
            forget();
          }
          return throwError(() => error);
        }),
        tap((session) => saveSession(session)),
        finalize(() => (renewal = null)),
        shareReplay(1),
      );
      return renewal;
    };

    const completion = (code: string): Observable<Session> => {
      const { flow, verificationId } = store.verification()!;
      return flow === 'registration'
        ? api.completeRegistration(verificationId, code)
        : api.completeLogin(verificationId, code);
    };

    const confirmCode = rxMethod<string>(
      pipe(
        tap(start),
        exhaustMap((code) =>
          completion(code).pipe(
            tapResponse({
              next: (session) => {
                const isNew = store.verification()?.flow === 'registration';
                saveSession(session);
                patchState(store, { pending: false, verification: null });
                // Someone who came for another page, such as an invited relative, is not asked about themselves first.
                void router.navigateByUrl(isNew && store.returnUrl() === '/' ? FIRST_RECORD_URL : store.returnUrl());
              },
              error: fail,
            }),
          ),
        ),
      ),
    );

    return {
      /** Whether a session is open; its access token may have expired, the session key renews it. */
      isSignedIn(): boolean {
        return store.session() !== null;
      },

      /** The session, renewed first when its access token has expired or is about to. */
      freshSession(session: Session, now: Date = new Date()): Observable<Session> {
        return new Date(session.expiresAt).getTime() - renewalMargin > now.getTime()
          ? of(session)
          : renewSession(session);
      },

      /** Renews the session whose access token was refused; the session ends if it cannot be renewed. */
      renewSession,

      requestRegistration: rxMethod<Registration>(
        pipe(
          tap(start),
          exhaustMap((registration) => awaitCode('registration', registration.email, api.requestRegistration(registration))),
        ),
      ),

      requestLogin: rxMethod<string>(
        pipe(
          tap(start),
          exhaustMap((email) => awaitCode('login', email, api.requestLogin(email))),
        ),
      ),

      confirmCode,

      /**
       * Logs in from a link carrying a login code, as if the code had been typed back: the API checks it the same
       * way, and a refused code leaves the person on the code step.
       */
      signInWithLink(link: LoginLink): void {
        patchState(store, { verification: { flow: 'login', verificationId: link.verificationId, email: link.email } });
        confirmCode(link.code);
      },

      /** Opens this page once signed in rather than the home page; anything but a page of the application is ignored. */
      returnAfterSignIn(url: string | undefined): void {
        patchState(store, { returnUrl: returnUrl(url) });
      },
      /** Forgets the code being waited for, to change the address or ask for a new code. */
      restart(): void {
        patchState(store, { verification: null, pending: false, error: null });
      },

      /** Asks the API for the account, which also proves the access token is still accepted. */
      refreshAccount: rxMethod<void>(
        pipe(
          switchMap(() =>
            api.currentAccount().pipe(
              tapResponse({
                next: (account) => {
                  const session = store.session();
                  if (session) {
                    saveSession({ ...session, account });
                  }
                },
                // A refused token is handled by the interceptor, which renews the session or ends it.
                error: () => undefined,
              }),
            ),
          ),
        ),
      ),

      /** Ends the session on the API too, so that its key renews it no more, and forgets it. */
      signOut(): void {
        const session = store.session();
        if (session) {
          // Signing out must work offline too: the session then only ends once left unused long enough.
          api.closeSession(session.sessionKey).subscribe({ error: () => undefined });
        }
        forget();
      },
    };
  }),
  withHooks((store, storage = inject(SESSION_STORAGE)) => ({
    onInit(): void {
      patchState(store, { session: storedSession(storage) });
    },
  })),
);
