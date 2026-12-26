import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { MemoryStorage } from '../../testing/memory-storage';
import { AuthApi } from './auth-api';
import { Account, Registration, Session, Verification } from './auth.models';
import { AuthStore, SESSION_STORAGE } from './auth.store';

const account: Account = { id: '1', email: 'ada@example.com', name: 'Ada' };
const session: Session = {
  accessToken: 'token',
  expiresAt: '2026-09-26T11:00:00Z',
  sessionKey: 'key-1',
  account,
};
const renewed: Session = {
  ...session,
  accessToken: 'renewed-token',
  expiresAt: '2026-09-26T11:15:00Z',
  sessionKey: 'key-2',
};

class FakeAuthApi {
  failure: HttpErrorResponse | null = null;
  readonly calls: string[] = [];

  requestRegistration({ email, givenName, surname }: Registration): Observable<Verification> {
    return this.answer(`requestRegistration ${email} ${givenName} ${surname}`, { verificationId: 'registration-1' });
  }

  completeRegistration(verificationId: string, code: string): Observable<Session> {
    return this.answer(`completeRegistration ${verificationId} ${code}`, session);
  }

  requestLogin(email: string): Observable<Verification> {
    return this.answer(`requestLogin ${email}`, { verificationId: 'login-1' });
  }

  completeLogin(verificationId: string, code: string): Observable<Session> {
    return this.answer(`completeLogin ${verificationId} ${code}`, session);
  }

  renewSession(sessionKey: string): Observable<Session> {
    return this.answer(`renewSession ${sessionKey}`, renewed);
  }

  closeSession(sessionKey: string): Observable<void> {
    return this.answer(`closeSession ${sessionKey}`, undefined);
  }

  currentAccount(): Observable<Account> {
    return this.answer('currentAccount', { ...account, name: 'Ada Lovelace' });
  }

  private answer<T>(call: string, value: T): Observable<T> {
    this.calls.push(call);
    return this.failure ? throwError(() => this.failure) : of(value);
  }
}

describe('AuthStore', () => {
  let api: FakeAuthApi;
  let storage: MemoryStorage;

  function createStore() {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthApi, useValue: api },
        { provide: SESSION_STORAGE, useValue: storage },
      ],
    });
    return TestBed.inject(AuthStore);
  }

  beforeEach(() => {
    api = new FakeAuthApi();
    storage = new MemoryStorage();
  });

  it('is signed out at first', () => {
    expect(createStore().isSignedIn()).toBe(false);
  });

  it('waits for the code once a registration is requested', () => {
    const store = createStore();

    store.requestRegistration({ email: 'ada@example.com', givenName: 'Ada', surname: 'Fictive' });

    expect(store.verification()).toEqual({
      flow: 'registration',
      verificationId: 'registration-1',
      email: 'ada@example.com',
    });
    expect(store.pending()).toBe(false);
  });

  it('explains why a request failed', () => {
    api.failure = new HttpErrorResponse({ status: 404, error: { code: 'account.not_found' } });
    const store = createStore();

    store.requestLogin('nobody@example.com');

    expect(store.verification()).toBeNull();
    expect(store.error()).toContain('Aucun compte');
  });

  it('completes the flow the code was sent for', () => {
    const store = createStore();
    store.requestLogin('ada@example.com');

    store.confirmCode('123456');

    expect(api.calls).toContain('completeLogin login-1 123456');
  });

  it('opens and keeps the session once the code is confirmed', () => {
    const store = createStore();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    store.requestRegistration({ email: 'ada@example.com', givenName: 'Ada', surname: 'Fictive' });

    store.confirmCode('123456');

    expect(store.session()).toEqual(session);
    expect(store.verification()).toBeNull();
    expect(JSON.parse(storage.getItem('genealogie.session')!)).toEqual(session);
    expect(navigate).toHaveBeenCalledWith('/my-record');
  });

  it('takes someone who logs in to their tree, without asking who they are', () => {
    const store = createStore();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    store.requestLogin('ada@example.com');

    store.confirmCode('123456');

    expect(navigate).toHaveBeenCalledWith('/');
  });

  it.each(['/family-trees', '/authorize?client_id=claude'])('takes someone who registered for %s straight there', (page) => {
    const store = createStore();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    store.returnAfterSignIn(page);
    store.requestRegistration({ email: 'ada@example.com', givenName: 'Ada', surname: 'Fictive' });

    store.confirmCode('123456');

    expect(navigate).toHaveBeenCalledWith(page);
  });

  it('opens the page that asked for a login once signed in', () => {
    const store = createStore();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    store.returnAfterSignIn('/authorize?client_id=claude');
    store.requestLogin('ada@example.com');

    store.confirmCode('123456');

    expect(navigate).toHaveBeenCalledWith('/authorize?client_id=claude');
  });

  it('never leaves the application once signed in', () => {
    const store = createStore();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    store.returnAfterSignIn('//attacker.example/');
    store.requestLogin('ada@example.com');

    store.confirmCode('123456');

    expect(navigate).toHaveBeenCalledWith('/');
  });

  it('logs in from a link carrying a login code', () => {
    const store = createStore();
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    store.signInWithLink({ email: 'ada@example.com', verificationId: 'login-1', code: '123456' });

    expect(api.calls).toEqual(['completeLogin login-1 123456']);
    expect(store.session()).toEqual(session);
  });

  it('leaves the person on the code step when the code of a link is refused', () => {
    api.failure = new HttpErrorResponse({ status: 400, error: { code: 'verification.expired' } });
    const store = createStore();

    store.signInWithLink({ email: 'ada@example.com', verificationId: 'login-1', code: '123456' });

    expect(store.session()).toBeNull();
    expect(store.verification()).toEqual({ flow: 'login', verificationId: 'login-1', email: 'ada@example.com' });
    expect(store.error()).toContain('expiré');
  });

  it('keeps waiting for the code when it is refused', () => {
    const store = createStore();
    store.requestRegistration({ email: 'ada@example.com', givenName: 'Ada', surname: 'Fictive' });
    api.failure = new HttpErrorResponse({ status: 400, error: { code: 'verification.wrong_code' } });

    store.confirmCode('000000');

    expect(store.session()).toBeNull();
    expect(store.verification()).not.toBeNull();
    expect(store.error()).toBe("Ce code n'est pas le bon.");
  });

  it('restores the session after a page reload, even once its access token has expired', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));

    const store = createStore();

    expect(store.account()).toEqual(account);
    expect(store.isSignedIn()).toBe(true);
  });

  it('does not restore a session kept before sessions had a key', () => {
    const { sessionKey: _, ...withoutKey } = session;
    storage.setItem('genealogie.session', JSON.stringify(withoutKey));

    expect(createStore().isSignedIn()).toBe(false);
  });

  it('uses the access token as long as it has not expired', () => {
    const store = createStore();
    let fresh: Session | undefined;

    store.freshSession(session, new Date('2026-09-26T10:50:00Z')).subscribe((value) => (fresh = value));

    expect(fresh).toEqual(session);
    expect(api.calls).toEqual([]);
  });

  it('renews the session shortly before its access token expires, and keeps the next key', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const store = createStore();
    let fresh: Session | undefined;

    store.freshSession(session, new Date('2026-09-26T10:59:45Z')).subscribe((value) => (fresh = value));

    expect(api.calls).toEqual(['renewSession key-1']);
    expect(fresh).toEqual(renewed);
    expect(JSON.parse(storage.getItem('genealogie.session')!)).toEqual(renewed);
  });

  it('does not renew again a session already renewed with the same key', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const store = createStore();
    store.renewSession(session).subscribe();

    store.renewSession(session).subscribe();

    expect(api.calls).toEqual(['renewSession key-1']);
    expect(store.session()).toEqual(renewed);
  });

  it('takes the session another tab renewed first', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const store = createStore();
    storage.setItem('genealogie.session', JSON.stringify(renewed));
    api.failure = new HttpErrorResponse({ status: 401, error: { code: 'session.ended' } });
    let fresh: Session | undefined;

    store.renewSession(session).subscribe((value) => (fresh = value));

    expect(fresh).toEqual(renewed);
    expect(store.session()).toEqual(renewed);
  });

  it('ends the session once it can no longer be renewed', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const store = createStore();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    api.failure = new HttpErrorResponse({ status: 401, error: { code: 'session.ended' } });

    store.renewSession(session).subscribe({ error: () => undefined });

    expect(store.session()).toBeNull();
    expect(storage.length).toBe(0);
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });

  it('keeps the session when the API cannot be reached to renew it', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const store = createStore();
    api.failure = new HttpErrorResponse({ status: 0 });

    store.renewSession(session).subscribe({ error: () => undefined });

    expect(store.session()).toEqual(session);
  });

  it('refreshes the account from the API', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const store = createStore();

    store.refreshAccount();

    expect(store.account()?.name).toBe('Ada Lovelace');
  });

  it('ends the session on the API and forgets everything on sign out', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const store = createStore();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    store.signOut();

    expect(api.calls).toEqual(['closeSession key-1']);
    expect(store.session()).toBeNull();
    expect(storage.length).toBe(0);
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });
});
